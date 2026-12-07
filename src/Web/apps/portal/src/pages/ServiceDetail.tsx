import { AegovAccordion, AegovAccordionItem, AegovBadge, AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink } from '@aegov/designsystem-react'
import { ApiError, ProblemAlert, draftsApi, referenceApi, useAsync, useLocale, useToast, type PublishedService, usePageTitle, localePath } from '@dsp/shared'
import { useAuth } from 'react-oidc-context'
import {
  BuildingsIcon,
  ClockIcon,
  CoinsIcon,
  CompassIcon,
  DevicesIcon,
  EmailIcon,
  ErrorPage,
  Fact,
  FactGrid,
  FileTextIcon,
  LinkRow,
  InfoIcon,
  ListChecksIcon,
  PageContainer,
  Panel,
  PhoneIcon,
  PrintIcon,
  QuestionIcon,
  QueueIcon,
  SealCheckIcon,
  ShareIcon,
  SkeletonDetail,
  SuccessIcon,
  UsersIcon,
  WarningIcon,
  cn,
  type IconProps,
  SectionHead,
} from '@dsp/ui'
import { useEffect, useMemo, useState, type ComponentType, type ReactNode } from 'react'
import { useParams } from 'react-router'
import { useServiceFormat } from '../catalog/format'
import { useServiceQuery, useTopics } from '../catalog/hooks'
import { catalog } from '../catalog/source'
import { DocumentsChecklist } from '../components/DocumentsChecklist'
import { ServiceCard } from '../components/ServiceCard'
import { useErrorLinks } from '../components/errorLinks'
import { HandoffNote, StartServiceLink } from '../components/StartService'

type Icon = ComponentType<IconProps>

/** First sentence of a summary (the page lead stays one sentence; the full text is in "About this service"). */
function firstSentence(text: string) {
  const m = /^(.+?[.!?؟。])(\s|$)/s.exec(text.trim())
  return m ? m[1] : text
}

const norm = (text: string) =>
  text
    .toLowerCase()
    .replace(/[\s.!?؟,،]+/g, ' ')
    .trim()

/**
 * The description for "About this service". The page lead shows only the summary's first sentence, so the full
 * description always stays, except when it says nothing more than the lead (migrated services often repeat it).
 */
function aboutText(description: string, lead: string) {
  const d = description.trim()
  return !d || norm(d) === norm(lead) ? '' : d
}

/** A processing-time note worth showing explains something; "One working day" under "1 working day" doesn't. */
const explains = (note: string) => note.trim().split(/\s+/).length > 4

/**
 * Migrated fee labels often repeat the amount ("AED 750 (Regular Examination)"), which the row already shows. Strip the
 * amount and keep the description; a label that was only an amount falls back to the group title.
 */
function feeLabel(label: string, fallback: string) {
  const cleaned = label
    .replace(/(AED|د\.إ|درهم(\s*إماراتي)?)\s*[\d.,]+|[\d.,]+\s*(AED|درهم(\s*إماراتي)?)/gi, '')
    .replace(/^[\s(:\-–]+|[\s):\-–]+$/g, '')
    .replace(/^\((.*)\)$/, '$1')
    .trim()
  return cleaned || fallback
}

/* ------------------------------------------------------------- sections */

/** One page section: a titled `Panel`, wrapped in the anchor the "On this page" links and scroll spy target. */
function Part({ id, title, icon, children }: { id: string; title: string; icon: Icon; children: ReactNode }) {
  return (
    <div id={id} className="scroll-mt-40">
      <Panel id={`${id}-h`} title={title} icon={icon}>
        {children}
      </Panel>
    </div>
  )
}

function useScrollSpy(ids: string[]) {
  const [active, setActive] = useState(ids[0])
  const key = ids.join(',')
  useEffect(() => {
    const observer = new IntersectionObserver(
      (entries) => {
        const visible = entries.filter((e) => e.isIntersecting).sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top)[0]
        if (visible) setActive(visible.target.id)
      },
      { rootMargin: '-20% 0px -70% 0px' },
    )
    key.split(',').forEach((id) => {
      const el = document.getElementById(id)
      if (el) observer.observe(el)
    })
    return () => observer.disconnect()
  }, [key])
  return active
}

/** "At a glance" key facts (shared `Fact` cards). */
/** Labels of a reference list's items in the reader's language (code when unknown). */
function useListLabels(list: string) {
  const { l } = useLocale()
  const { data } = useAsync((signal) => referenceApi.list(list, signal), `ref-list:${list}`)
  return (code: string) => {
    const item = data?.items.find((i) => i.code === code)
    return item ? l(item.labels) || code : undefined
  }
}

/** Short values shown as tags (applicant types, channels). */
function Tags({ values }: { values: string[] }) {
  return (
    <ul className="mt-1 flex flex-wrap gap-1.5">
      {values.map((v) => (
        <li key={v} className="max-w-full">
          {/* AEGOV badges never wrap (nowrap in their shadow root); long labels wrap here instead of being cut. */}
          <AegovBadge variant="aeblack" size="sm" className="max-w-full">
            <span className="whitespace-normal">{v}</span>
          </AegovBadge>
        </li>
      ))}
    </ul>
  )
}

function AtAGlance({ facts }: { facts: Array<{ key: string; icon: Icon; label: string; value: ReactNode }> }) {
  const { t } = useLocale()
  if (!facts.length) return null
  return (
    <section aria-labelledby="glance-h" className="mt-8">
      <h2 id="glance-h" className="sr-only">
        {t('detail.atAGlance')}
      </h2>
      <FactGrid className="lg:grid-cols-3">
        {facts.map((f) => (
          <Fact key={f.key} label={f.label} icon={f.icon}>
            <span className="break-words">{f.value}</span>
          </Fact>
        ))}
      </FactGrid>
    </section>
  )
}

function ServiceBody({ service }: { service: PublishedService }) {
  const doc = service.document
  const { t, l, formatDate, money } = useLocale()
  const toast = useToast()
  const { fee, time, channel } = useServiceFormat()
  const channelLabel = useListLabels('application-channels')
  const applicantLabel = useListLabels('applicant-types')
  const channels = (doc.channels ?? []).map((c) => channelLabel(c) ?? channel(c))
  const applicants = (doc.applicantTypes ?? []).map((c) => applicantLabel(c)).filter((x): x is string => !!x)
  const applicantNote = doc.eligibleApplicants ? l(doc.eligibleApplicants) : ''
  const topics = useTopics()
  const explicitSlugs = doc.relatedServices ?? []
  const explicit = useServiceQuery({ filters: { slug: explicitSlugs }, pageSize: 4 }, explicitSlugs.length > 0)
  const sameTopic = useServiceQuery({
    filters: { topic: [doc.topic] },
    sort: ['-popularity', 'name'],
    pageSize: 5,
  })
  const topic = topics.data?.find((x) => x.slug === doc.topic)
  const docCount = (doc.documentGroups ?? []).reduce((n, g) => n + g.documents.length, 0)
  const applicantSteps = (doc.steps ?? []).filter((s) => s.actor === 'applicant').length

  // Related services the document names (in its order), then others in the same topic.
  const relatedServices = useMemo(() => {
    const named = explicitSlugs.map((slug) => explicit.data?.items.find((s) => s.slug === slug)).filter((s): s is NonNullable<typeof s> => !!s)
    const topical = (sameTopic.data?.items ?? []).filter((s) => s.slug !== doc.slug && !named.some((n) => n.id === s.id))
    return [...named, ...topical].slice(0, 4)
  }, [explicit.data, sameTopic.data, explicitSlugs, doc.slug])

  const lead = firstSentence(l(doc.summary))
  const about = aboutText(l(doc.description), lead)
  const timeNote = doc.processingTime?.note && explains(l(doc.processingTime.note)) ? l(doc.processingTime.note) : ''
  const hasAbout = !!about || !!timeNote || !!doc.outputs?.length

  const sections: Array<{
    id: string
    title: string
    icon: Icon
    show: boolean
  }> = [
    { id: 'about', title: t('detail.about'), icon: InfoIcon, show: hasAbout },
    {
      id: 'requirements',
      title: t('detail.requirements'),
      icon: SealCheckIcon,
      show: !!doc.requirements?.length,
    },
    {
      id: 'documents',
      title: t('detail.documents'),
      icon: FileTextIcon,
      show: docCount > 0,
    },
    {
      id: 'steps',
      title: t('detail.steps'),
      icon: ListChecksIcon,
      show: !!doc.steps?.length,
    },
    {
      id: 'fees',
      title: t('detail.serviceFees'),
      icon: CoinsIcon,
      show: !!(doc.fees.groups?.length || doc.fees.fines?.length),
    },
    {
      id: 'faqs',
      title: t('detail.faqs'),
      icon: QuestionIcon,
      show: !!doc.faqs?.length,
    },
    {
      id: 'contact',
      title: t('detail.contact'),
      icon: PhoneIcon,
      show: !!doc.contact,
    },
  ]
  const shown = sections.filter((s) => s.show)
  const sec = Object.fromEntries(sections.map((s) => [s.id, s])) as Record<string, (typeof sections)[number]>
  const active = useScrollSpy(shown.map((s) => s.id))

  const external = doc.application.mode === 'external'
  const auth = useAuth()
  // A saved draft turns "Start service" into "Continue your draft" (in-portal services only).
  const draft = useAsync(
    (signal) => (auth.isAuthenticated && !external ? draftsApi.get(service.id, signal).catch(() => null) : Promise.resolve(null)),
    `draft:${service.id}:${auth.isAuthenticated}`,
  )
  const startHref = external ? (doc.application.externalUrl ?? undefined) : `/services/${doc.slug}/apply`
  const canStart = service.isActive && !!startHref

  const share = async () => {
    const url = window.location.href
    if (navigator.share) {
      try {
        await navigator.share({ title: l(doc.name), url })
      } catch {
        // dismissed
      }
    } else {
      await navigator.clipboard?.writeText(url)
      toast.success(t('detail.linkCopied'))
    }
  }

  const pt = doc.processingTime
  // Tiles carry the short form only ("20 working days"); the explanatory note sits in "About this service".
  const timeText = time(pt)
  const facts = [
    {
      key: 'time',
      icon: ClockIcon,
      label: t('detail.processingTime'),
      value: timeText,
    },
    {
      key: 'fee',
      icon: CoinsIcon,
      label: t('detail.fees'),
      value: fee(doc.fees.summary),
    },
    {
      key: 'channels',
      icon: DevicesIcon,
      label: t('detail.howToApply'),
      value: channels.length ? <Tags values={channels} /> : '',
    },
    {
      key: 'who',
      icon: UsersIcon,
      label: t('detail.whoCanApply'),
      value:
        applicants.length || applicantNote ? (
          <>
            {applicants.length > 0 && <Tags values={applicants} />}
            {applicantNote && <span className={cn('block text-sm font-normal text-aeblack-600', applicants.length > 0 && 'mt-2')}>{applicantNote}</span>}
          </>
        ) : (
          ''
        ),
    },
    {
      key: 'docs',
      icon: FileTextIcon,
      label: t('detail.documents'),
      value: docCount ? t('detail.documentsToPrepare', { count: docCount }) : '',
    },
    {
      key: 'availability',
      icon: QueueIcon,
      label: t('detail.availability'),
      value: doc.availability ? l(doc.availability) : '',
    },
  ].filter((f) => f.value)

  const startLink = (size: 'base' | 'lg', full = true) => (canStart ? <StartServiceLink doc={doc} size={size} full={full} hasDraft={!!draft.data} /> : null)

  return (
    <div className="pb-28 lg:pb-0 print:pb-0">
      <AegovBreadcrumbs key={topic?.slug ?? '-'} separator="chevron" className="print:hidden">
        <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
        <AegovBreadcrumbsItem href={localePath('/services')}>{t('nav.services')}</AegovBreadcrumbsItem>
        {topic && <AegovBreadcrumbsItem href={localePath(`/services?f.topic=${encodeURIComponent(topic.slug)}`)}>{l(topic.name)}</AegovBreadcrumbsItem>}
        <AegovBreadcrumbsItem>{l(doc.name)}</AegovBreadcrumbsItem>
      </AegovBreadcrumbs>
      <header className="enter mt-6 print:mt-0">
        <h1 className="max-w-4xl text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{l(doc.name)}</h1>
        <p className="mt-3 max-w-3xl text-lg text-aeblack-600">{lead}</p>
        {/* The primary action and its cost sit in the title block, above the fold, between sm and lg (phones use the
            bottom bar; from lg the sticky "Ready to apply?" panel carries it, so one gold button per viewport). */}
        {canStart && (
          <div className="mt-6 hidden flex-wrap items-center gap-x-5 gap-y-3 sm:flex lg:hidden print:hidden">
            <StartServiceLink doc={doc} size="lg" hasDraft={!!draft.data} />
            <p className="flex items-center gap-2 text-aeblack-600">
              <CoinsIcon aria-hidden="true" className="size-5 text-aeblack-500" />
              <span className="font-semibold text-aeblack-800">{fee(doc.fees.summary)}</span>
            </p>
          </div>
        )}
      </header>
      {!service.isActive && (
        <AegovCallout variant="warning" className="mt-6 block">
          {t('detail.notAvailable')}
        </AegovCallout>
      )}

      <AtAGlance facts={facts} />

      <div className="grid grid-cols-1 gap-6 pt-6 pb-16 lg:grid-cols-service-md lg:gap-8 xl:grid-cols-service print:block print:pb-0">
        {/* On this page */}
        <nav aria-label={t('detail.onThisPage')} className="hidden xl:block print:hidden">
          <div className="sticky top-sticky-gap">
            <p className="mb-2 text-sm font-semibold text-aeblack-500">{t('detail.onThisPage')}</p>
            <ul className="grid border-s border-aeblack-100">
              {shown.map((s) => (
                <li key={s.id}>
                  <a
                    href={`#${s.id}`}
                    aria-current={active === s.id ? 'location' : undefined}
                    className={cn(
                      '-ms-px flex min-h-11 items-center gap-2 border-s-2 px-3.5 py-2 text-md no-underline transition-colors duration-200 hover:text-aeblack-800 focus-visible:outline-2 focus-visible:outline-primary-600',
                      active === s.id ? 'border-primary-600 font-medium text-aeblack-800' : 'border-transparent text-aeblack-500',
                    )}
                  >
                    <s.icon className="size-4" weight={active === s.id ? 'fill' : 'regular'} />
                    {s.title}
                  </a>
                </li>
              ))}
            </ul>
          </div>
        </nav>

        {/* Content */}
        <div className="flex min-w-0 max-w-3xl flex-col gap-6">
          {hasAbout && (
            <Part id="about" title={sec.about.title} icon={sec.about.icon}>
              <div className="flex flex-col gap-8">
                {about && <p className="whitespace-pre-line text-lg leading-relaxed text-aeblack-600">{about}</p>}
                {timeNote && (
                  <div>
                    <h3 className="mb-3 flex items-center gap-2 text-lg font-bold text-aeblack-800">
                      <ClockIcon aria-hidden="true" className="size-5 text-primary-700" />
                      {t('detail.processingTime')}
                    </h3>
                    <p className="whitespace-pre-line text-aeblack-600">{timeNote}</p>
                  </div>
                )}
                {doc.outputs && doc.outputs.length > 0 && (
                  <div>
                    <h3 className="mb-3 text-lg font-bold text-aeblack-800">{t('detail.outputs')}</h3>
                    <ul className="flex flex-col gap-2 text-aeblack-600">
                      {doc.outputs.map((o, i) => (
                        <li key={i} className="flex gap-2.5">
                          <FileTextIcon aria-hidden="true" className="mt-0.5 size-5 shrink-0 text-primary-700" />
                          {l(o)}
                        </li>
                      ))}
                    </ul>
                  </div>
                )}
              </div>
            </Part>
          )}

          {sec.requirements.show && (
            <Part id="requirements" title={sec.requirements.title} icon={sec.requirements.icon}>
              <ul className="flex flex-col gap-3">
                {doc.requirements!.map((r, i) => (
                  <li key={i} className="flex gap-3 text-aeblack-600">
                    <SuccessIcon aria-hidden="true" className="mt-0.5 size-5 shrink-0 text-aegreen-700" />
                    {l(r)}
                  </li>
                ))}
              </ul>
            </Part>
          )}

          {sec.documents.show && (
            <Part id="documents" title={sec.documents.title} icon={sec.documents.icon}>
              <DocumentsChecklist slug={doc.slug} groups={doc.documentGroups ?? []} />
            </Part>
          )}

          {sec.steps.show && (
            <Part id="steps" title={sec.steps.title} icon={sec.steps.icon}>
              <p className="mb-5 text-aeblack-600">{t('detail.stepsSummary', { count: applicantSteps })}</p>
              <ol className="flex flex-col">
                {doc.steps!.map((s, i) => {
                  const mine = s.actor === 'applicant'
                  const n = doc.steps!.slice(0, i + 1).filter((x) => x.actor === 'applicant').length
                  return (
                    <li key={i} className="relative flex gap-4 pb-7 last:pb-0">
                      {i < doc.steps!.length - 1 && <span aria-hidden="true" className="absolute start-5 top-11 bottom-1 w-px bg-aeblack-100" />}
                      <span
                        aria-hidden="true"
                        className={cn(
                          'relative grid size-10 shrink-0 place-items-center rounded-full text-sm font-semibold',
                          mine ? 'bg-primary-600 text-whitely-50' : 'border border-aeblack-100 bg-whitely-50 text-aeblack-500',
                        )}
                      >
                        {mine ? n : <BuildingsIcon className="size-5" />}
                      </span>
                      <div className="pt-1.5">
                        <p className={cn('text-xs font-semibold', mine ? 'text-primary-700' : 'text-aeblack-500')}>
                          {mine ? t('detail.actorApplicant') : t('detail.actorMinistry')}
                        </p>
                        <p className={mine ? 'text-aeblack-800' : 'text-aeblack-500'}>{l(s.text)}</p>
                      </div>
                    </li>
                  )
                })}
              </ol>
            </Part>
          )}

          {sec.fees.show && (
            <Part id="fees" title={sec.fees.title} icon={sec.fees.icon}>
              <div className="flex flex-col divide-y divide-aeblack-100 *:py-6 *:first:pt-0 *:last:pb-0">
                {(doc.fees.groups ?? []).map((g, i) => (
                  <div key={i}>
                    <h3 className="mb-2 text-lg font-bold text-aeblack-800">{l(g.title)}</h3>
                    <ul className="flex flex-col divide-y divide-aeblack-100">
                      {g.items.map((it, j) => (
                        <li key={j} className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 py-2.5 text-aeblack-600">
                          <span>{feeLabel(l(it.label), l(g.title))}</span>
                          <strong className="font-semibold text-aeblack-800 tabular-nums">{money(it.amount, doc.fees.summary.currency)}</strong>
                        </li>
                      ))}
                    </ul>
                  </div>
                ))}
                {doc.fees.fines && doc.fees.fines.length > 0 && (
                  <div>
                    <h3 className="mb-2 text-lg font-bold text-aeblack-800">{t('detail.fines')}</h3>
                    {/* Fines are information, not an error: neutral ink with a warning icon. */}
                    <ul className="flex flex-col gap-2.5 text-aeblack-600">
                      {doc.fees.fines.map((f, i) => (
                        <li key={i} className="flex gap-2.5">
                          <WarningIcon aria-hidden="true" className="mt-0.5 size-5 shrink-0 text-aeblack-500" />
                          <span>
                            {l(f.text)}
                            {f.amounts?.map((a) => (
                              <strong key={a} className="ms-2 font-semibold text-aeblack-800 tabular-nums">
                                {money(a, doc.fees.summary.currency)}
                              </strong>
                            ))}
                          </span>
                        </li>
                      ))}
                    </ul>
                  </div>
                )}
              </div>
            </Part>
          )}

          {sec.faqs.show && (
            <Part id="faqs" title={sec.faqs.title} icon={sec.faqs.icon}>
              <AegovAccordion headingLevel={3} isBordered isMultiple className="print:hidden">
                {doc.faqs!.map((f, i) => (
                  <AegovAccordionItem key={i} heading={l(f.question)}>
                    <p className="text-aeblack-600">{l(f.answer)}</p>
                  </AegovAccordionItem>
                ))}
              </AegovAccordion>
              {/* On paper the answers are written out (closed accordion panels would print empty). */}
              <dl className="hidden space-y-4 print:block">
                {doc.faqs!.map((f, i) => (
                  <div key={i} className="break-inside-avoid">
                    <dt className="font-semibold text-aeblack-800">{l(f.question)}</dt>
                    <dd className="mt-1 text-aeblack-600">{l(f.answer)}</dd>
                  </div>
                ))}
              </dl>
            </Part>
          )}

          {sec.contact.show && doc.contact && (
            <Part id="contact" title={sec.contact.title} icon={sec.contact.icon}>
              <ul className="grid gap-x-8 gap-y-1 grid-cols-contacts">
                {doc.contact.phone && (
                  <li>
                    <LinkRow href={`tel:${doc.contact.phone.replace(/\s/g, '')}`} icon={PhoneIcon} label={t('footerX.contactLabel')} value={<span dir="ltr">{doc.contact.phone}</span>} />
                  </li>
                )}
                {doc.contact.email && (
                  <li>
                    <LinkRow href={`mailto:${doc.contact.email}`} icon={EmailIcon} label={t('footerX.emailLabel')} value={doc.contact.email} />
                  </li>
                )}
              </ul>
            </Part>
          )}
        </div>

        {/* Ready to apply? (sticky under the header) */}
        <aside aria-labelledby="ready-h" className="min-w-0 print:hidden">
          <div className="sticky top-sticky-gap">
            <Panel id="ready-h" title={t('detail.readyToApply')}>
              <div className="flex flex-col gap-4">
                {/* Below lg the fixed bottom bar carries the start button; the panel keeps the context only. */}
                {canStart ? <div className="hidden lg:block">{startLink('lg')}</div> : <p className="text-aeblack-600">{t('detail.notAvailable')}</p>}
                <HandoffNote doc={doc} className="text-sm leading-relaxed text-aeblack-600" />
                {docCount > 0 && (
                  <div className="border-t border-aeblack-100 pt-3">
                    <LinkRow href="#documents" icon={ListChecksIcon} label={t('detail.documents')} value={t('detail.documentsToPrepare', { count: docCount })} />
                  </div>
                )}
                <div className="flex flex-wrap gap-1">
                  <AegovButton appearance="link" variant="primary" size="sm" onAegovButtonClick={() => void share()}>
                    <ShareIcon className="size-4" />
                    {t('detail.share')}
                  </AegovButton>
                  <AegovButton appearance="link" variant="primary" size="sm" onAegovButtonClick={() => window.print()}>
                    <PrintIcon className="size-4" />
                    {t('detail.print')}
                  </AegovButton>
                </div>
                <p className="flex items-center gap-2 border-t border-aeblack-100 pt-3.5 text-sm text-aeblack-500">
                  <ClockIcon aria-hidden="true" className="size-4" />
                  {t('detail.updated', {
                    date: formatDate(service.publishedAt),
                  })}
                </p>
              </div>
            </Panel>
          </div>
        </aside>
      </div>

      {relatedServices.length > 0 && (
        <section className="border-t border-aeblack-100 pt-12 pb-16 print:hidden" aria-labelledby="related">
          <SectionHead id="related" className="mb-6" title={t('detail.related')} />
          <ul className="stagger-children grid gap-4 grid-cols-related">
            {relatedServices.map((s) => (
              <li key={s.id} className="min-w-0">
                <ServiceCard service={s} />
              </li>
            ))}
          </ul>
        </section>
      )}

      {/* Mobile: "Ready to apply?" bottom bar */}
      {canStart && (
        <div className="fixed inset-x-0 bottom-0 z-30 border-t border-aeblack-100 bg-whitely-50 pt-3 pb-safe lg:hidden print:hidden">
          <PageContainer className="flex items-center gap-3">
            <div className="min-w-0 flex-1">
              <p className="text-xs text-aeblack-500">{t('detail.readyToApply')}</p>
              <p className="truncate text-sm font-semibold text-aeblack-800">{fee(doc.fees.summary)}</p>
            </div>
            <StartServiceLink doc={doc} />
          </PageContainer>
        </div>
      )}
    </div>
  )
}

export default function ServiceDetail() {
  const { slug = '' } = useParams()
  const { t, l } = useLocale()
  const { data, error, loading, reload } = useAsync((signal) => catalog.service(slug, signal), slug)
  usePageTitle(data ? l(data.document.name) : undefined)
  const notFound = error instanceof ApiError && error.status === 404
  const errorLinks = useErrorLinks()
  return (
    <PageContainer as="main" id="main-content" className="pt-4">
      {loading && !data && <SkeletonDetail facts={6} />}
      {notFound ? (
        <ErrorPage
          code={404}
          title={t('detail.serviceNotFound')}
          icon={<CompassIcon weight="duotone" className="size-16" />}
          links={errorLinks}
          linksTitle={t('notFound.helpful')}
          actions={
            <AegovLink href={localePath('/services')} appearance="solid" variant="primary">
              {t('nav.allServices')}
            </AegovLink>
          }
        >
          {t('common.notFoundText')}
        </ErrorPage>
      ) : (
        <ProblemAlert error={error} className="my-8" actions={<AegovButton onAegovButtonClick={reload}>{t('common.retry')}</AegovButton>} />
      )}
      {data && <ServiceBody service={data} />}
    </PageContainer>
  )
}
