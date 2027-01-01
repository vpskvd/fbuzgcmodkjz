//! RNNoise on the mono WASAPI input only. All timestamps are in 100 ns units.
use crate::{SharedState, SECOND_100NS};
use nnnoiseless::DenoiseState;
use std::sync::atomic::Ordering;

const N: usize = DenoiseState::FRAME_SIZE;
const RATE: i64 = crate::audio::OUT_RATE as i64;
const _: () = assert!(RATE == 48_000 && N == 480);
fn ticks(samples: usize) -> i64 {
    samples as i64 * SECOND_100NS / RATE
}

struct Frame {
    pcm: [f32; N],
    pts: i64,
    len: usize,
}

impl Frame {
    fn empty() -> Self {
        Self {
            pcm: [0.; N],
            pts: 0,
            len: 0,
        }
    }
}

struct Filter {
    model: Box<DenoiseState<'static>>,
    wet: f32,
    input: Frame,
    previous: Frame,
    next_pts: Option<i64>,
}

impl Filter {
    fn new(percent: u32) -> Self {
        Self {
            model: DenoiseState::new(),
            wet: percent as f32 / 100.,
            input: Frame::empty(),
            previous: Frame::empty(),
            next_pts: None,
        }
    }

    fn step(&mut self, shared: &SharedState) {
        let mut clean = [0f32; N];
        self.model.process_frame(&mut clean, &self.input.pcm);
        // RNNoise overlap-add reconstructs the *preceding* 10 ms block.
        // Discard the priming output. Align both the dry signal and its
        // original timestamp with the reconstructed frame for parallel mixing.
        let dry = &self.previous;
        if dry.len != 0 {
            let mut out = [0u8; 2 * N];
            for ((bytes, &source), filtered) in out
                .chunks_exact_mut(2)
                .zip(&dry.pcm)
                .zip(clean)
                .take(dry.len)
            {
                let value = source + self.wet * (filtered - source);
                bytes.copy_from_slice(&(value.round() as i16).to_le_bytes());
            }
            shared.push_mic_at(&out[..dry.len * 2], dry.len as u32, dry.pts);
        }
        std::mem::swap(&mut self.previous, &mut self.input);
        self.input.len = 0;
    }

    fn finish(&mut self, shared: &SharedState) {
        if self.input.len != 0 {
            self.input.pcm[self.input.len..].fill(0.);
            self.step(shared);
        }
        if self.previous.len != 0 {
            self.input.pcm.fill(0.);
            self.step(shared);
        }
        self.next_pts = None;
    }
}

pub(crate) struct MicStream<'a> {
    shared: &'a SharedState,
    percent: u32,
    filter: Option<Box<Filter>>,
}

impl<'a> MicStream<'a> {
    pub fn new(shared: &'a SharedState) -> Self {
        Self {
            shared,
            percent: shared.mic_suppression.load(Ordering::Acquire),
            filter: None,
        }
    }

    pub fn interrupt(&mut self) {
        // Never feed samples from the other side of a pause or dropout
        // into the model. Only drain PCM that was accepted before the gap.
        if let Some(mut f) = self.filter.take() {
            f.finish(self.shared);
        }
    }

    pub fn packet(&mut self, data: &[u8], pts: i64, discontinuous: bool) {
        let frames = data.len() / 2;
        // Keep the model warm for strength changes. Crossing bypass must
        // flush the old lookahead before emitting unfiltered microphone PCM.
        let percent = self.shared.mic_suppression.load(Ordering::Acquire);
        if percent != self.percent {
            if percent == 0 {
                self.interrupt();
            } else if let Some(f) = self.filter.as_mut() {
                f.wet = percent as f32 / 100.;
            }
            self.percent = percent;
        }
        if self.percent == 0 {
            self.shared.push_mic_at(data, frames as u32, pts);
            return;
        }
        if discontinuous
            || self
                .filter
                .as_ref()
                .and_then(|f| f.next_pts)
                .is_some_and(|expected| expected.abs_diff(pts) > ticks(1) as u64)
        {
            self.interrupt();
        }
        let f = self
            .filter
            .get_or_insert_with(|| Box::new(Filter::new(self.percent)));
        f.next_pts = Some(pts + ticks(frames));
        for (i, sample) in data.chunks_exact(2).enumerate() {
            if f.input.len == 0 {
                f.input.pts = pts + ticks(i);
            }
            f.input.pcm[f.input.len] = i16::from_le_bytes([sample[0], sample[1]]) as f32;
            f.input.len += 1;
            if f.input.len == N {
                f.step(self.shared);
            }
        }
    }
}

impl Drop for MicStream<'_> {
    fn drop(&mut self) {
        self.interrupt();
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::{Engine, IR_SetMicSuppression, IR_FAIL, IR_OK};

    fn signal(n: usize) -> Vec<i16> {
        let mut x = 1701u32;
        (0..n)
            .map(|_| {
                x = x.wrapping_mul(1664525).wrapping_add(1013904223);
                (x >> 16) as i16 / 12
            })
            .collect()
    }

    fn run(input: &[i16], percent: u32, chunk: usize) -> Vec<i16> {
        let mut engine = Engine::new();
        assert_eq!(unsafe { IR_SetMicSuppression(&mut engine, percent) }, IR_OK);
        let s = &engine.shared;
        let mut mic = MicStream::new(s);
        for (i, part) in input.chunks(chunk).enumerate() {
            let bytes: Vec<_> = part.iter().flat_map(|x| x.to_le_bytes()).collect();
            mic.packet(&bytes, ticks(i * chunk), false);
        }
        drop(mic);
        let ring = s.mring.lock().unwrap();
        assert_eq!(s.mic_frames.load(Ordering::Relaxed) as usize, input.len());
        assert_eq!(ring.front().unwrap().pts100ns, 0);
        let last = ring.back().unwrap();
        assert!((last.pts100ns + ticks(last.frames as usize) - ticks(input.len())).abs() <= 1);
        assert!(s.aring.lock().unwrap().is_empty());
        ring.iter()
            .flat_map(|p| {
                p.data
                    .chunks_exact(2)
                    .map(|b| i16::from_le_bytes([b[0], b[1]]))
            })
            .collect()
    }

    #[test]
    fn bypass_is_bit_exact_and_strength_is_bounded() {
        let x = signal(N * 7 + 53);
        assert_eq!(run(&x, 0, 131), x);
        let mut e = Engine::new();
        assert_eq!(unsafe { IR_SetMicSuppression(&mut e, 101) }, IR_FAIL);
        assert_eq!(
            unsafe { IR_SetMicSuppression(std::ptr::null_mut(), 50) },
            IR_FAIL
        );
    }

    #[test]
    fn aligned_mix_across_packet_sizes_and_partial_tail() {
        let x = signal(N * 14 + 37);
        let wet = run(&x, 100, N);
        assert_eq!(wet, run(&x, 100, 137));
        let half = run(&x, 50, 1300);
        for ((a, b), m) in x.iter().zip(wet).zip(half) {
            assert!((*a as i32 + b as i32 - 2 * m as i32).abs() <= 2);
        }
        assert_eq!(run(&[0; N + 23], 100, 200), vec![0; N + 23]);
    }

    #[test]
    fn voice_band_and_broadband_backgrounds() {
        let broadband = signal(48_000);
        // Model continuous fan noise and a 120 Hz hum, with a second
        // of lead-in for the model. Also track the much harder loud,
        // full-band sample separately. Attenuation depends on the source.
        let mut low = 0.0;
        let fan: Vec<_> = signal(96_000)
            .into_iter()
            .enumerate()
            .map(|(i, v)| {
                low = 0.93 * low + 0.07 * v as f64;
                let phase = i as f64 * 120.0 * std::f64::consts::TAU / RATE as f64;
                (low + 180.0 * phase.sin()) as i16
            })
            .collect();
        let attenuation = |input: &[i16], percent, start| {
            let output = run(input, percent, N);
            let power = |samples: &[i16]| {
                samples[start..]
                    .iter()
                    .map(|&v| (v as f64).powi(2))
                    .sum::<f64>()
            };
            10.0 * (power(&output) / power(input)).log10()
        };
        let wide = attenuation(&broadband, 100, 12_000);
        let medium = attenuation(&fan, 80, 48_000);
        let full = attenuation(&fan, 100, 48_000);
        eprintln!("Background dB: broadband {wide:.1}, fan 80% {medium:.1}, fan 100% {full:.1}");
        assert!(wide < -3.0);
        assert!(medium < -10.0 && full < -20.0);
    }

    #[test]
    fn gap_and_pause_preserve_timestamps_and_clear_history() {
        let s = SharedState::new();
        s.mic_suppression.store(75, Ordering::Release);
        let mut stream = MicStream::new(&s);
        stream.packet(&[23; N * 2 + 30], 500, false);
        stream.packet(&[0; N * 2], 1_000_000, true);
        stream.interrupt();
        stream.packet(&[0; 128], 2_000_000, false);
        drop(stream);
        let q = s.mring.lock().unwrap();
        assert_eq!(q.len(), 4);
        assert_eq!(q[0].pts100ns, 500);
        assert_eq!(q[1].frames, 15);
        assert_eq!(q[2].pts100ns, 1_000_000);
        assert_eq!(q[3].pts100ns, 2_000_000);
        assert!(q.iter().skip(2).all(|p| p.data.iter().all(|&b| b == 0)));
    }

    #[test]
    fn short_unflagged_gap_does_not_splice_half_frames() {
        let s = SharedState::new();
        s.mic_suppression.store(90, Ordering::Release);
        let mut mic = MicStream::new(&s);
        mic.packet(&[23; N], 0, false);
        mic.packet(&[0; N], ticks(N + N/2), false);
        drop(mic);
        let q = s.mring.lock().unwrap();
        assert_eq!(q.len(), 2);
        assert_eq!(q[0].frames, 240);
        assert_eq!(q[1].pts100ns, 150_000);
        assert!(q[1].data.iter().all(|&x| x == 0));
    }

    #[test]
    fn live_strength_preserves_pending_samples_and_bypass() {
        let mut engine = Engine::new();
        let s = engine.shared.clone();
        s.running.store(true, Ordering::Release);
        let mut mic = MicStream::new(&s);
        for (i, strength) in [0, 90, 45, 0, 100, 0].into_iter().enumerate() {
            assert_eq!(unsafe { IR_SetMicSuppression(&mut engine, strength) }, IR_OK);
            mic.packet(&[19; 1440], ticks(i * 720), false);
            assert_eq!(mic.percent, strength);
        }
        drop(mic);
        assert_eq!(s.mic_frames.load(Ordering::Acquire), 4320);
        let q = s.mring.lock().unwrap();
        assert_eq!(q.back().unwrap().data, vec![19;1440]);
        let mut at = 0;
        for packet in q.iter() {
            assert_eq!(packet.pts100ns, ticks(at));
            at += packet.frames as usize;
        }
    }

    #[test]
    fn live_save_collects_pending_filtered_frame_without_extending_clip() {
        let s = SharedState::new();
        s.running.store(true, Ordering::Release);
        s.mic_suppression.store(80, Ordering::Release);
        let mut stream = MicStream::new(&s);
        stream.packet(&[0; N * 4], 0, false);
        assert_eq!(s.mring.lock().unwrap().len(), 1);
        std::thread::scope(|scope| {
            let save = scope.spawn(|| s.audio_snapshot(true, ticks(N + 130), std::time::Instant::now() + std::time::Duration::from_millis(45)));
            stream.packet(&[0; N * 2], ticks(2 * N), false);
            let audio = save.join().unwrap();
            assert_eq!(audio.len(), 2);
            assert_eq!(audio[1].frames, 130);
            assert_eq!(audio[1].data.len(), 260);
        });
    }

    #[test]
    fn device_query_works_on_both_com_apartments() {
        use windows::Win32::System::Com::*;
        let query = |model| {
            std::thread::spawn(move || unsafe {
                CoInitializeEx(None, model).ok().unwrap();
                let list = crate::audio::mic_devices();
                let default = crate::audio::mic_default_name();
                CoUninitialize();
                (list, default)
            })
            .join()
            .unwrap()
        };
        let sta = query(COINIT_APARTMENTTHREADED);
        let mta = query(COINIT_MULTITHREADED);
        assert!(sta == mta, "microphone lists differ across COM apartments");
    }
}
