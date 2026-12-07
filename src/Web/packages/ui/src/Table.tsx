import type { ReactNode, ThHTMLAttributes, TdHTMLAttributes } from 'react'
import { cn } from './utils'

/**
 * Data table. AEGOV has no table component ("not in library"), so this is a native <table> with a
 * caption, scoped header cells, AEGOV tokens and a horizontal scroll wrapper. Put row actions in
 * `AegovButton size="sm"` / `AegovDropdown`.
 */
export function DataTable({ caption, captionHidden = true, children, className, minWidth = 'md' }: { caption: string; captionHidden?: boolean; children: ReactNode; className?: string; minWidth?: 'sm' | 'md' | 'lg' }) {
  const min = minWidth === 'sm' ? 'min-w-2xl' : minWidth === 'md' ? 'min-w-4xl' : 'min-w-5xl'
  return (
    <div className={cn('w-full overflow-x-auto rounded-xl border border-aeblack-100 bg-whitely-50', className)} tabIndex={0} role="region" aria-label={caption}>
      <table className={cn('w-full border-collapse text-start text-sm', min)}>
        <caption className={captionHidden ? 'sr-only' : 'p-4 text-start font-semibold text-aeblack-800'}>{caption}</caption>
        {children}
      </table>
    </div>
  )
}

export function THead({ children }: { children: ReactNode }) {
  return (
    <thead className="bg-whitely-200 text-aeblack-600">
      <tr>{children}</tr>
    </thead>
  )
}

export function Th({ className, scope = 'col', ...props }: ThHTMLAttributes<HTMLTableCellElement>) {
  // Column headers carry the header rule; row headers (scope="row") sit in the body's divided rows.
  return <th scope={scope} {...props} className={cn('whitespace-nowrap px-4 py-3 text-start font-semibold', scope === 'col' && 'border-b border-aeblack-100', className)} />
}

export function TBody({ children, empty, isEmpty, colSpan }: { children: ReactNode; empty?: ReactNode; isEmpty?: boolean; colSpan?: number }) {
  return (
    <tbody className="divide-y divide-aeblack-100 text-aeblack-800">
      {isEmpty ? (
        <tr>
          <td colSpan={colSpan} className="p-6 text-center text-aeblack-500">
            {empty}
          </td>
        </tr>
      ) : (
        children
      )}
    </tbody>
  )
}

export function Tr({ children, className }: { children: ReactNode; className?: string }) {
  return <tr className={cn('transition-colors hover:bg-whitely-100', className)}>{children}</tr>
}

export function Td({ className, ...props }: TdHTMLAttributes<HTMLTableCellElement>) {
  return <td {...props} className={cn('px-4 py-3 align-middle', className)} />
}
