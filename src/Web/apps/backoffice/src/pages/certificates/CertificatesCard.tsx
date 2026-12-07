import { certificatesApi, useAsync, useLocale, type Certificate, type CertificateStatus } from '@/shared'
import { CheckCircleIcon, DownloadSimpleIcon, ProhibitIcon, SealCheckIcon, WarningIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge, type Tone } from '@/components/app/StatusBadges'
import { TextAreaInput } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { AlertDialog, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle } from '@/components/ui/alert-dialog'

const TONE: Record<CertificateStatus, Tone> = { Valid: 'green', Suspended: 'camel', Expired: 'slate', Revoked: 'red', Superseded: 'slate' }

export function CertificateStatusBadge({ status }: { status: CertificateStatus }) {
  const { t } = useLocale()
  const icon = status === 'Valid' ? CheckCircleIcon : status === 'Revoked' ? ProhibitIcon : status === 'Suspended' ? WarningIcon : undefined
  return <ToneBadge tone={TONE[status] ?? 'slate'} icon={icon} label={t(`certificates.status.${status}`, { defaultValue: status })} />
}

/** Certificates issued for an application or a registry record: status, PDF download and revoke. Hidden when there are none. */
export function CertificatesCard({ applicationId, itemId }: { applicationId?: string; itemId?: string }) {
  const { t, l, formatDateTime } = useLocale()
  const { has } = useAccess()
  const canRevoke = has(P.certificatesManage)
  const { data, reload } = useAsync(
    (signal) => (has(P.documentsView) ? certificatesApi.search({ applicationId, itemId }, signal).catch(() => []) : Promise.resolve([])),
    `certificates:${applicationId ?? ''}:${itemId ?? ''}`,
  )
  const [revoking, setRevoking] = useState<Certificate>()
  const [reason, setReason] = useState('')
  const [busy, setBusy] = useState(false)
  const [downloading, setDownloading] = useState<string>()

  if (!data || data.length === 0) return null

  const download = async (c: Certificate) => {
    setDownloading(c.id)
    try {
      await certificatesApi.download(c)
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setDownloading(undefined)
    }
  }

  const revoke = async () => {
    if (!revoking || !reason.trim()) return
    setBusy(true)
    try {
      await certificatesApi.revoke(revoking.id, reason.trim())
      toast.success(t('certificates.revoked', { number: revoking.number }))
      setRevoking(undefined)
      reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section aria-labelledby="certificates-heading" className="flex flex-col gap-3">
      <h2 id="certificates-heading" className="flex items-center gap-2 text-base font-semibold">
        <SealCheckIcon aria-hidden="true" />
        {t('certificates.title')}
      </h2>
      <ul className="flex flex-col gap-2">
        {data.map((c) => (
          <li key={c.id} className="flex flex-wrap items-center gap-3 rounded-lg border p-3">
            <div className="flex min-w-0 flex-1 flex-col gap-1">
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-medium">{l(c.title) || c.templateCode}</span>
                <span dir="ltr" className="font-mono text-xs text-muted-foreground">
                  {c.number}
                </span>
                <CertificateStatusBadge status={c.status} />
              </div>
              <p className="text-xs text-muted-foreground">
                {t('certificates.issuedTo', { holder: l(c.holderName) || '—', at: formatDateTime(c.issuedAt) })}
                {c.expiresAt && ` · ${t('certificates.validUntil', { at: formatDateTime(c.expiresAt) })}`}
              </p>
              {c.statusReason && <p className="text-xs text-muted-foreground">{t('certificates.reason', { reason: c.statusReason })}</p>}
            </div>
            <div className="flex gap-1 whitespace-nowrap">
              <Button size="sm" variant="outline" onClick={() => void download(c)} disabled={downloading === c.id}>
                {downloading === c.id ? <Spinner /> : <DownloadSimpleIcon aria-hidden="true" />}
                {t('certificates.download')}
              </Button>
              {canRevoke && (c.status === 'Valid' || c.status === 'Suspended') && (
                <Button
                  size="sm"
                  variant="ghost"
                  className="text-destructive"
                  onClick={() => {
                    setReason('')
                    setRevoking(c)
                  }}
                >
                  <ProhibitIcon aria-hidden="true" />
                  {t('certificates.revoke')}
                </Button>
              )}
            </div>
          </li>
        ))}
      </ul>
      <AlertDialog open={!!revoking} onOpenChange={(o) => !o && !busy && setRevoking(undefined)}>
        <AlertDialogContent>
          {revoking && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void revoke()
              }}
            >
              <AlertDialogHeader>
                <AlertDialogTitle>{t('certificates.revokeTitle', { number: revoking.number })}</AlertDialogTitle>
                <AlertDialogDescription>
                  {t('certRevoke.lead', { number: revoking.number, holder: l(revoking.holderName) || '—' })} {t('certificates.revokeLead')}
                </AlertDialogDescription>
              </AlertDialogHeader>
              <TextAreaInput id="cert-revoke-reason" label={t('certificates.revokeReason')} hint={t('certRevoke.reasonHint')} isRequired rows={3} value={reason} onChange={setReason} />
              <AlertDialogFooter>
                <Button type="button" variant="outline" disabled={busy} onClick={() => setRevoking(undefined)}>
                  {t('common.cancel')}
                </Button>
                <Button type="submit" variant="destructive" disabled={busy || !reason.trim()}>
                  {busy && <Spinner />}
                  {t('certificates.revoke')}
                </Button>
              </AlertDialogFooter>
            </form>
          )}
        </AlertDialogContent>
      </AlertDialog>
    </section>
  )
}
