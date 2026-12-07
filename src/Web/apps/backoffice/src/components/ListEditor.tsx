import { useLocale } from '@/shared'
import { ArrowDownIcon, ArrowUpIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'

function IconAction({ label, onClick, disabled, destructive, children }: { label: string; onClick: () => void; disabled?: boolean; destructive?: boolean; children: ReactNode }) {
  return (
    <Tooltip>
      <TooltipTrigger asChild>
        <Button type="button" variant="ghost" size="icon-sm" aria-label={label} disabled={disabled} onClick={onClick} className={destructive ? 'text-destructive hover:bg-destructive/10 hover:text-destructive' : undefined}>
          {children}
        </Button>
      </TooltipTrigger>
      <TooltipContent>{label}</TooltipContent>
    </Tooltip>
  )
}

/** Ordered list editor with add / move / remove. */
export function ListEditor<T>({ label, items, onChange, create, render }: { label: string; items: T[] | undefined; onChange: (items: T[]) => void; create: () => T; render: (item: T, update: (next: T) => void, index: number) => ReactNode }) {
  const { t, formatNumber } = useLocale()
  const list = items ?? []
  const move = (from: number, to: number) => {
    const next = [...list]
    const [x] = next.splice(from, 1)
    next.splice(to, 0, x)
    onChange(next)
  }
  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-2 text-sm font-semibold">{label}</legend>
      {list.map((item, i) => (
        <div key={i} className="rounded-lg border bg-background/60 p-4">
          <div className="mb-3 flex items-center justify-between gap-2">
            <span className="text-xs font-semibold text-muted-foreground">#{formatNumber(i + 1)}</span>
            <div className="flex gap-1">
              <IconAction label={t('editor.moveUp')} disabled={i === 0} onClick={() => move(i, i - 1)}>
                <ArrowUpIcon aria-hidden="true" />
              </IconAction>
              <IconAction label={t('editor.moveDown')} disabled={i === list.length - 1} onClick={() => move(i, i + 1)}>
                <ArrowDownIcon aria-hidden="true" />
              </IconAction>
              <IconAction label={t('common.remove')} destructive onClick={() => onChange(list.filter((_, j) => j !== i))}>
                <TrashIcon aria-hidden="true" />
              </IconAction>
            </div>
          </div>
          {render(item, (next) => onChange(list.map((x, j) => (j === i ? next : x))), i)}
        </div>
      ))}
      <div>
        <Button type="button" variant="outline" size="sm" onClick={() => onChange([...list, create()])}>
          <PlusIcon aria-hidden="true" />
          {t('editor.add')}
        </Button>
      </div>
    </fieldset>
  )
}
