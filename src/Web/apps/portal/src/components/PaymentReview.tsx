import { AegovButton, AegovModal } from '@aegov/designsystem-react'
import { useAsync, useLocale, type ApplicationDetail, type Payment } from '@dsp/shared'
import { CreditCardIcon, DescriptionList, Inset, PrintIcon, ShieldIcon, SuccessIcon } from '@dsp/ui'
import { catalog } from '../catalog/source'
import { printPart } from '../lib/print'

/**
 * Payment review: before money moves, the citizen sees the amount, what it is for, the fee breakdown, who pays and where
 * they'll be taken. Nothing is charged until "Pay … now" is pressed.
 */
export function PaymentReview({ app, amount, currency, payer, open, busy, onClose, onConfirm }: {
  app: ApplicationDetail
  amount: number
  /** Empty or missing: the default currency. */
  currency?: string
  payer: string
  open: boolean
  busy: boolean
  onClose: () => void
  onConfirm: () => void
}) {
  const { t, l, formatMoney, money: moneyNode } = useLocale()
  const service = useAsync((signal) => (open ? catalog.service(app.serviceId, signal) : Promise.resolve(null)), `pay-review:${app.serviceId}:${open}`)
  const lines = (service.data?.document.fees.groups ?? []).flatMap((g) => g.items.map((it) => ({ label: l(it.label), amount: it.amount })))
  const money = formatMoney(amount, currency)
  return (
    <AegovModal isOpen={open} label={t('payReview.title')} size="base" onAegovModalClose={onClose}>
      <div className="flex flex-col gap-5">
        <h2 className="text-lg font-bold text-aeblack-800">{t('payReview.title')}</h2>
        <Inset>
          <p className="text-sm text-aeblack-500">{t('payReview.amount')}</p>
          <p className="text-3xl font-semibold text-aeblack-800 tabular-nums">{moneyNode(amount, currency)}</p>
        </Inset>
        <DescriptionList
          columns={1}
          items={[
            { term: t('payReview.for'), value: l(app.serviceName) },
            { term: t('payReview.reference'), value: <span dir="ltr">{app.referenceNumber}</span> },
            { term: t('payReview.payer'), value: payer },
          ]}
        />
        {lines.length > 1 && (
          <section aria-labelledby="pay-breakdown">
            <h3 id="pay-breakdown" className="mb-2 text-base font-semibold text-aeblack-800">
              {t('payReview.breakdown')}
            </h3>
            <p className="mb-2 text-sm text-aeblack-500">{t('payReview.breakdownHint')}</p>
            <ul className="flex flex-col divide-y divide-aeblack-100 text-sm">
              {lines.map((line, i) => (
                <li key={i} className="flex justify-between gap-4 py-2 text-aeblack-600">
                  <span>{line.label}</span>
                  <span className="font-medium text-aeblack-800 tabular-nums">{moneyNode(line.amount, currency)}</span>
                </li>
              ))}
            </ul>
          </section>
        )}
        <p className="flex items-start gap-2 text-sm text-aeblack-600">
          <ShieldIcon className="mt-0.5 size-4 shrink-0" />
          {t('payReview.gateway')}
        </p>
        <div className="flex flex-wrap justify-end gap-3">
          <AegovButton appearance="outline" variant="neutral-max" isDisabled={busy} onAegovButtonClick={onClose}>
            {t('payReview.notNow')}
          </AegovButton>
          <AegovButton isLoading={busy} onAegovButtonClick={onConfirm}>
            <CreditCardIcon className="size-5" />
            {t('payReview.confirm', { amount: money })}
          </AegovButton>
        </div>
      </div>
    </AegovModal>
  )
}

/** Receipt for a completed payment (printable). */
export function PaymentReceipt({ app, payment }: { app: ApplicationDetail; payment: Payment }) {
  const { t, l, money, formatDateTime } = useLocale()
  return (
    <section aria-labelledby="receipt-h" className="flex flex-col gap-4" data-printable>
      <h3 id="receipt-h" className="flex items-center gap-2 text-base font-semibold text-aegreen-700">
        <SuccessIcon className="size-5 text-aegreen-700" />
        {t('payReview.receiptTitle')}
      </h3>
      <DescriptionList
        columns={1}
        items={[
          { term: t('details.amount'), value: <span className="tabular-nums">{money(payment.amount, payment.currency)}</span> },
          { term: t('payReview.for'), value: l(app.serviceName) },
          { term: t('payReview.reference'), value: <span dir="ltr">{app.referenceNumber}</span> },
          ...(payment.transactionReference ? [{ term: t('details.transaction'), value: <span dir="ltr">{payment.transactionReference}</span> }] : []),
          ...(payment.paidAt ? [{ term: t('details.paidAt'), value: formatDateTime(payment.paidAt) }] : []),
        ]}
      />
      <div className="print:hidden">
        <AegovButton appearance="outline" variant="primary" size="sm" onAegovButtonClick={(e) => printPart(e.target)}>
          <PrintIcon className="size-4" />
          {t('payReview.printReceipt')}
        </AegovButton>
      </div>
    </section>
  )
}
