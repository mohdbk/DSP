/**
 * Printing. `window.print()` prints the whole page through the portal print stylesheet (index.css: no site chrome,
 * no side panels). `printPart(event.target)` prints only the closest `[data-printable]` around the clicked button (a
 * receipt, a verification result): the rest of the page is hidden for the print and restored afterwards.
 */
export function printPart(from: EventTarget | null) {
  const part = from instanceof Element ? from.closest<HTMLElement>('[data-printable]') : null
  if (!part) return window.print()
  const root = document.documentElement
  part.setAttribute('data-print-part', '')
  root.setAttribute('data-print-part', '')
  const done = () => {
    part.removeAttribute('data-print-part')
    root.removeAttribute('data-print-part')
    window.removeEventListener('afterprint', done)
  }
  window.addEventListener('afterprint', done)
  window.print()
}
