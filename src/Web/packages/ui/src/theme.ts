import { useSyncExternalStore } from 'react'

/** Subscribes to the `dark` class on <html> (set by the accessibility panel / display-init.js). */
function subscribe(onChange: () => void) {
  if (typeof document === 'undefined') return () => {}
  const observer = new MutationObserver(onChange)
  observer.observe(document.documentElement, { attributes: true, attributeFilter: ['class'] })
  return () => observer.disconnect()
}

const isDark = () => typeof document !== 'undefined' && document.documentElement.classList.contains('dark')

/** True while the dark appearance is active (class-based `html.dark`, AEGOV convention). */
export function useDarkMode(): boolean {
  return useSyncExternalStore(subscribe, isDark, () => false)
}
