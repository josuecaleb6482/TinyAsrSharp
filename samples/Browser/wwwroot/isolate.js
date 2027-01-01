// Registers sw.js and reloads once, so that the page is isolated and the engine can use threads. The app starts after
// that, so the reload never interrupts it. Where service workers fail, the app runs with one thread.
async function needsReload() {
  if (crossOriginIsolated || !isSecureContext || !("serviceWorker" in navigator)) return false;
  try {
    await navigator.serviceWorker.register("sw.js");
    await Promise.race([navigator.serviceWorker.ready, new Promise((_, no) => setTimeout(no, 5000, new Error("timeout")))]);
  } catch (e) {
    console.warn("The page is not isolated: the engine will use one thread.", e);
    return false;
  }
  if (sessionStorage.getItem("isolated")) return false;
  sessionStorage.setItem("isolated", "1");
  return true;
}

if (await needsReload()) location.reload(); else await Blazor.start();
