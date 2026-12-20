# Настройки · инвентаризация и переход
Источник — Core.cs:104–268, 480–566, 900–941, MainWindow.xaml.cs:539–583, 2165–3290, MainWindow.ExperimentalDesign.cs, mediaplayer/player.js, engine/rust/src. Здесь «пуск» означает применение при следующем запуске сессии, в оригинале при сохранении захват может быть перезапущен. Перезапуск всей программы для штатных UI-параметров не нужен.
Если не указано иное, поля публичные, хранятся в %APPDATA%→ReplayBuffer→settings.json, запись через временный файл, Flush и замену, для немедленных изменений есть SaveFields. В колонке «Условие» описан оригинал. В Retracement действует отдельная копия в %LOCALAPPDATA%→Retracement, применение единым снимком. Смена источника остаётся в черновике. Save или Ctrl+S при активной записи очищает буфер и запускает захват с новыми настройками.

Поле | Заводское и диапазон | Условие, действие и применение | Retracement
---|---|---|---
ReplayDurationSeconds | 60, 30/60/120 либо 5–600 целых | всегда, окно кольца и глубина IR_Save, пуск. При загрузке ≤0 →60 | 5–600 целых, фактическое заполнение буфера
FrameRate | 60, 30/60/120 | всегда, темп и битрейт, зависит от GPU и источника, пуск | то же
QualityPreset | Balanced, Low/Balanced/High | всегда, 10/20/30 Мбит/с × fps/60 × clamp(√(пиксели/2073600),0.35,2), до 160. Старые Quality/Ultra/VeryHigh →High. Пуск | три режима
EncoderChoice | Auto, Hardware, Software | всегда, аппаратный MFT или программный, пуск. IR_ENCODER может переопределить | показывается фактический тип
CaptureMethod | Auto, Wgc, Dxgi | монитор, для игры принудительно WGC. Авто предпочитает доступный DXGI. У WGC без поддержки borderless возможна замена на DXGI, пуск | явный WGC с системной рамкой
CaptureTarget | Display, SpecificWindows | всегда, Window/ActiveWindow мигрируют к SpecificWindows. Пуск | экран или игра
SpecificWindows | [], Name/Executable/Keyword | только игры, совпадение exe и подстроки заголовка, сохраняется сразу с ReloadGameRules | единый черновик, проверка дублей
CaptureMonitorIndex | −1, 0…N−1 | только экран, −1 → первый монитор. Индекс может измениться при переподключении. Пуск | список из движка
CaptureClientArea | true/false, true | скрыто, бит 1 для области окна WGC, пуск | доступно для игры
CaptureCursor | true/false, true | оба режима, бит 2, композитинг указателя, пуск | оба режима
CaptureBorder | false | сбрасывается при загрузке и инициализации, WGC запрашивает отключение рамки, Windows может отказать | штатная индикация WGC
CaptureRoundedCorners | true/false, true | скрыто. Бит 8 передаётся только для дисплея, проверяется для окна. Фактически у игры всегда запрашивается отключение скругления DWM | сохраняются углы Windows
CaptureSecondaryWindows | true/false, false | скрыто, бит 16, IncludeSecondaryWindows где поддерживается, пуск | доступно для игры
RecordSystemAudio | true/false, true | всегда, WASAPI устройство в Display, процесс игры в SpecificWindows, пуск | сохраняется логика
SystemAudioMode | All, SelectedApps | звук включён, для выбранных программ Windows ≥20348, пуск | фильтр с проверкой поддержки
SystemAudioApps | [] имён exe | SelectedApps, чистка регистра и дублей. Пусто = нет системной дорожки. Обнаружение сессий или ручной ввод, пуск | пустой выбор блокирует сохранение
RecordMicrophone | true/false, true | всегда, отдельный PCM-поток смешивается с системным. Пуск | выключен при первом старте
MicSuppression | 0–100%, по умолчанию 0 | при включённом микрофоне | Audio → Voice → Noise Suppression. При 0% обработка выключена, при 100% используется только сигнал RNNoise. Применяется при сохранении параметров захвата.
Microphone | пусто/auto → имя стандартного устройства | микрофон включён, доступные endpoint по имени, обновление списка, пуск | системный по умолчанию или имя
HotkeyModifiers | 4 Shift, маска Alt 1 Ctrl 2 Shift 4 Win 8 | совместно с VK, сразу RegisterHotKey, защита от повтора, конфликт откатывается | Ctrl+Shift+F8, конфликт проверяется. Alt запрещён, старое сочетание с ним не регистрируется
HotkeyVk | 83 S, виртуальный код | вместе с предыдущим, захват клавиш, допускается отпускание модификатора | буквы, цифры и F1…F24 с модификаторами Ctrl, Shift, Win или F-клавиша
SaveDestination | пусто → MyVideos/replays, путь | всегда, запись и пересканирование при сохранении, нужен доступ | MyVideos/Retracement Clips, без переноса чужих файлов
DebugLogging | false/true | сразу, подробность временного журнала, обычные события пишутся отдельно | локальная диагностика по согласию
DarkMode | по Windows при первом старте, bool | тема сразу | тёмная, светлая, системная
ExperimentalDesign | false/true | сразу, высокий контраст блокирует, эффекты зависят от Windows | единые темы Dark, Light и System, движение зависит от Windows
AppMinimizedNotificationShown | false/true | скрыто, первый уход в фон, запись сразу | уведомление регулируется
BackgroundNotice | Once | поле сериализуется, потребителя помимо декларации в HEAD нет | отдельное управление уведомлениями
AutoCheckUpdates | true/false | запуск проверки GitHub при старте или вручную, сеть | только по кнопке Check Update, без фоновых запросов
Start with Windows | определяется по команде в HKCU Run, ReplayBuffer | переключатель и трей, --tray со следующего входа | при входе в Windows зарегистрированная копия запускает Instant Replay в трее с сохранённым источником
ir_vol, ir_muted | 1 в [0,1], 0 или 1 | localStorage плеера, сразу | раздельный профиль
Скорость, диапазон, кадр | 1×, весь клип, целый кадр | в памяти плеера, 0,25…2×, минимум 0,15 с, свободно/16:9/4:3/9:16/1:1, ≥16 чётных пикселей | те же ограничения
IR_ENCODER, IR_GPU | не заданы | переменные среды, sw/software, hw/hardware, auto и 0 для отключения GPU-пути соответственно. При инициализации | префикс RETRACEMENT_
IR_IMPROVED_CONVERT | не задана | среда, 1 выбирает другой путь конвертации, при старте потока | префикс RETRACEMENT_
IR_DEBUG_ADAPTER, IR_DEBUG_POINTER | отсутствуют | среда, наличие включает вывод диагностических данных DXGI, пуск | префикс RETRACEMENT_

Служебные параметры ABI не равны пользовательским настройкам. Бит 32 для следования за текущим окном не выставляется RecorderEngine. Бит 64 автоматически выбирает аудио процесса игры, 128 — масштабирование битрейта. Размер вывода ограничен 3840×2160. Тайминги, бюджет и лимиты не выдаются за переключатели.

### Retracement 1.4.0

New profiles start in Display mode. The remembered captureTarget wins on later startups. Users can change the source in the header. Settings contains Games, Audio and Application. Library contains All Clips and Favorites. Storage controls the folder and reserve. The clean profile and accepted ranges are defined in src/Profile.cs. The application stores per-user preferences and favorites under %LOCALAPPDATA%\\Retracement. First launch can copy the prior profile. It does not replace an existing settings.json.

Theme, desktop notifications, close-to-tray behavior and diagnostic logging persist after 360 ms without touching the live engine. Capture settings, startup, shortcut, folder and reserve are draft changes. Save, Ctrl+S or explicitly starting capture commits valid changes. While recording, Save or Ctrl+S resets unsaved footage even if the draft is unchanged. Stopping capture does not commit pending edits. Saving a clip uses the last committed settings. A new destination refreshes the indexed library without moving existing files.

The Application page has no density, manual motion or component browser controls. System motion preferences are respected. Check Update is manual. Update appears after the client validates a newer stable installer entry. The app does not bind Alt shortcuts or use Tab to traverse WebView controls. OS dialogs still follow Windows behavior.
