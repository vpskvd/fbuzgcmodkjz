(function () {
  "use strict";

  const bar = document.getElementById("bar");
  const opaque = window.matchMedia("(prefers-contrast: more), (forced-colors: active), (prefers-reduced-transparency: reduce)");
  let experimental = false;
  let effects = false;
  let glass = null;

  function apply() {
    document.body.classList.toggle("experimental", experimental);
    const enabled = experimental && effects && !opaque.matches && typeof window.liquidGlass === "function";
    if (enabled && glass === null) {
      glass = window.liquidGlass(bar, { scale: -60, chroma: 4, blur: 4, fallbackBlur: 16 });
    } else if (!enabled && glass !== null) {
      glass.destroy();
      glass = null;
    }
    document.body.classList.toggle("player-glass", glass !== null);
  }

  window.setExperimentalPlayerDesign = (enabled, systemEffects) => {
    experimental = enabled;
    effects = systemEffects;
    apply();
  };

  opaque.addEventListener("change", apply);
  window.addEventListener("pagehide", () => {
    glass?.destroy();
    glass = null;
  });
})();
