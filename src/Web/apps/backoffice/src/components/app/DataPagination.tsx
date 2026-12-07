import { useLocale } from '@/shared'
import { CaretDoubleLeftIcon, CaretDoubleRightIcon, CaretLeftIcon, CaretRightIcon } from '@phosphor-icons/react'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'

/**
 * Pager: "1–25 of 120", optional rows-per-page choice and first / previous / next / last (numbers via Intl).
 * Hidden when everything fits on one page and no page-size choice is offered.
 */
export function DataPagination({
  page,
  pageSize,
  totalCount,
  onPageChange,
  pageSizeOptions,
  onPageSizeChange,
}: {
  page: number
  pageSize: number
  totalCount: number
  onPageChange: (page: number) => void
  pageSizeOptions?: number[]
  onPageSizeChange?: (size: number) => void
}) {
  const { t, formatNumber, dir } = useLocale()
  const pages = Math.max(1, Math.ceil(totalCount / pageSize))
  const sizes = onPageSizeChange && pageSizeOptions?.length ? pageSizeOptions : undefined
  if (pages <= 1 && (!sizes || totalCount <= Math.min(...sizes))) return null
  const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const to = Math.min(totalCount, page * pageSize)
  return (
    <nav aria-label={t('common.pagination')} className="flex flex-wrap items-center justify-between gap-3">
      <div className="flex flex-wrap items-center gap-4">
        <p className="text-sm text-muted-foreground tabular-nums" aria-live="polite">
          {t('common.range', { from: formatNumber(from), to: formatNumber(to), total: formatNumber(totalCount) })}
        </p>
        {sizes && (
          <div className="flex items-center gap-2">
            <span id="page-size-label" className="text-sm text-muted-foreground">
              {t('common.rowsPerPage')}
            </span>
            <Select dir={dir} value={String(pageSize)} onValueChange={(v) => onPageSizeChange?.(Number(v))}>
              <SelectTrigger size="sm" className="w-20" aria-labelledby="page-size-label">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {sizes.map((n) => (
                  <SelectItem key={n} value={String(n)}>
                    {formatNumber(n)}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        )}
      </div>
      {pages > 1 && (
        <div className="flex items-center gap-1.5">
          <span className="me-2 text-sm text-muted-foreground tabular-nums">{t('common.pageOf', { page: formatNumber(page), pages: formatNumber(pages) })}</span>
          <Button variant="outline" size="icon-sm" disabled={page <= 1} aria-label={t('common.firstPage')} onClick={() => onPageChange(1)}>
            <CaretDoubleLeftIcon className="rtl:-scale-x-100" aria-hidden="true" />
          </Button>
          <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
            <CaretLeftIcon className="rtl:-scale-x-100" aria-hidden="true" />
            {t('common.previous')}
          </Button>
          <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => onPageChange(page + 1)}>
            {t('common.next')}
            <CaretRightIcon className="rtl:-scale-x-100" aria-hidden="true" />
          </Button>
          <Button variant="outline" size="icon-sm" disabled={page >= pages} aria-label={t('common.lastPage')} onClick={() => onPageChange(pages)}>
            <CaretDoubleRightIcon className="rtl:-scale-x-100" aria-hidden="true" />
          </Button>
        </div>
      )}
    </nav>
  )
}
