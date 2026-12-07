import { catalogAdminApi, useLocale, type AdminService, type ServiceVersion } from '@/shared'
import { ClockCounterClockwiseIcon, EyeIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { EmptyState, TableCard } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { VersionStateBadge } from '@/components/app/StatusBadges'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ScrollArea } from '@/components/ui/scroll-area'
import { Table, TableBody, TableCaption, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'

/** Version history with a read-only JSON view of any version. */
export function VersionsTab({ service }: { service: AdminService | undefined }) {
  const { t, formatDateTime } = useLocale()
  const [viewing, setViewing] = useState<ServiceVersion>()
  const [busy, setBusy] = useState<number>()

  if (!service || service.versions.length === 0) return <EmptyState icon={ClockCounterClockwiseIcon} title={t('editor.noVersions')} />
  const versions = [...service.versions].sort((a, b) => b.version - a.version)

  const view = async (version: number) => {
    setBusy(version)
    try {
      setViewing(await catalogAdminApi.version(service.id, version))
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
    }
  }

  return (
    <>
      <TableCard>
        <Table>
          <TableCaption className="sr-only">{t('editor.versions')}</TableCaption>
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead>{t('editor.version')}</TableHead>
              <TableHead>{t('catalog.state')}</TableHead>
              <TableHead>{t('editor.createdBy')}</TableHead>
              <TableHead>{t('editor.publishedAt')}</TableHead>
              <TableHead className="text-end">{t('tasks.actions')}</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {versions.map((v) => (
              <TableRow key={v.version}>
                <TableCell className="font-medium" dir="ltr">
                  v{v.version}
                </TableCell>
                <TableCell>
                  <VersionStateBadge state={v.state} />
                </TableCell>
                <TableCell>
                  {v.createdBy}
                  <span className="block text-xs text-muted-foreground">{formatDateTime(v.createdAt)}</span>
                </TableCell>
                <TableCell>
                  {v.publishedAt ? formatDateTime(v.publishedAt) : <span className="text-muted-foreground">{t('common.noValue')}</span>}
                  {v.publishedBy && <span className="block text-xs text-muted-foreground">{v.publishedBy}</span>}
                </TableCell>
                <TableCell className="text-end">
                  <Button size="sm" variant="ghost" disabled={busy === v.version} onClick={() => void view(v.version)}>
                    {busy === v.version ? <Spinner /> : <EyeIcon aria-hidden="true" />}
                    {t('editor.view')}
                  </Button>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableCard>
      <Dialog open={!!viewing} onOpenChange={(o) => !o && setViewing(undefined)}>
        <DialogContent className="sm:max-w-3xl">
          {viewing && (
            <>
              <DialogHeader>
                <DialogTitle>{t('editor.versionTitle', { v: viewing.version, state: t(`editor.state.${viewing.state}`) })}</DialogTitle>
                <DialogDescription>{[viewing.createdBy, formatDateTime(viewing.createdAt)].filter(Boolean).join(' · ')}</DialogDescription>
              </DialogHeader>
              <ScrollArea className="h-96 rounded-md border bg-muted">
                <pre dir="ltr" className="p-4 font-mono text-xs">
                  {JSON.stringify(viewing.document, null, 2)}
                </pre>
              </ScrollArea>
            </>
          )}
        </DialogContent>
      </Dialog>
    </>
  )
}
