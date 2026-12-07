/*
 * Applies the stored appearance settings (accessibility panel) before the first paint, so contrast, text size and
 * reduced motion never flash. The portal has no dark appearance. Mirrors packages/shared/src/lib/displaySettings.ts
 * (storage key "dsp.display"); the app re-applies the same settings once it boots.
 * A classic, render-blocking external script (not inline) so it also works under a strict CSP.
 */
(function () {
  var html = document.documentElement
  var s = {}
  try {
    s = JSON.parse(window.localStorage.getItem('dsp.display') || '{}') || {}
  } catch (e) {
    s = {}
  }
  if (s.contrast === 'high') html.setAttribute('data-contrast', 'high')
  if (s.motion === 'reduce') html.setAttribute('data-motion', 'reduce')
  if (s.textSize === 'lg' || s.textSize === 'xl') html.setAttribute('data-text-size', s.textSize)
  try {
    // The language in the address wins (/ar/…), then the remembered one; the app applies the full rules once it boots.
    var fromPath = /^\/([a-z]{2,3})(\/|$)/i.exec(window.location.pathname)
    var lang = fromPath ? fromPath[1].toLowerCase() : window.localStorage.getItem('dsp.portal.lang')
    if (lang === 'ar') {
      html.setAttribute('lang', 'ar')
      html.setAttribute('dir', 'rtl')
    }
  } catch (e) {
    /* ignore */
  }
})()
