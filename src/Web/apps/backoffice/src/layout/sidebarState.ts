/** Initial sidebar state: the user's last choice (cookie written by the sidebar), else expanded from 1024 px (icon rail on tablets). */
export function initialSidebarOpen() {
  const saved = /(?:^|; )sidebar_state=(true|false)/.exec(document.cookie)?.[1]
  if (saved) return saved === 'true'
  return window.matchMedia('(min-width: 1024px)').matches
}
