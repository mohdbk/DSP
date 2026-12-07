import type { ComponentType, ReactNode } from 'react'
import { LinkCard } from './Cards'
import { cn } from './utils'

export type ErrorPageLink = { href: string; label: string; Icon?: ComponentType<{ className?: string }>; external?: boolean }

/**
 * Full error page: message column (h1, explanation, actions and "pages that might help" as small link cards) next
 * to a quiet bordered panel holding the icon and the code. The panel is hidden below lg so the message comes first
 * on phones. `eyebrow` is accepted for compatibility but never rendered. Use as the page's only `main` content.
 */
export function ErrorPage({ code, title, children, actions, icon, links, linksTitle, className }: { code?: number | string; eyebrow?: ReactNode; title: ReactNode; children?: ReactNode; actions?: ReactNode; icon: ReactNode; links?: ErrorPageLink[]; linksTitle?: ReactNode; className?: string }) {
  return (
    <div className={cn('grid grid-cols-1 gap-10 py-10 lg:grid-cols-hero lg:items-center lg:gap-14 lg:py-16', className)}>
      <div className="flex flex-col gap-5">
        <div className="enter flex flex-col gap-5">
          <h1 className="text-h4 font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{title}</h1>
          {children && <div className="max-w-xl text-lg text-pretty text-aeblack-600">{children}</div>}
          {actions && <div className="mt-2 flex flex-wrap gap-3">{actions}</div>}
        </div>
        {links && links.length > 0 && (
          <nav aria-labelledby="error-links" className="mt-6 border-t border-aeblack-100 pt-6">
            {linksTitle && (
              <h2 id="error-links" className="mb-3 text-sm font-semibold text-aeblack-800">
                {linksTitle}
              </h2>
            )}
            <ul className="stagger-children grid grid-cols-1 gap-3 sm:grid-cols-2">
              {links.map(({ href, label, Icon, external }) => (
                <li key={href}>
                  <LinkCard href={href} title={label} icon={Icon} external={external} size="sm" />
                </li>
              ))}
            </ul>
          </nav>
        )}
      </div>

      <div aria-hidden="true" className="enter relative hidden min-h-96 place-items-center rounded-xl border border-aeblack-100 bg-whitely-50 lg:grid">
        <span className="grid size-32 place-items-center rounded-2xl bg-primary-50 text-primary-700">{icon}</span>
        {code !== undefined && <span className="absolute start-8 bottom-6 text-h3 font-bold tracking-tight text-aeblack-200 tabular-nums">{code}</span>}
      </div>
    </div>
  )
}
