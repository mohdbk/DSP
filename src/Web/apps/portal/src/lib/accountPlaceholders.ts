import type { ApplicationSummary, NotificationItem } from '@dsp/shared'

/*
 * Generated placeholder data for the signed-in pages' loading skeletons (AutoSkeleton). Personal data is never
 * remembered between visits, so these are always sample shapes of typical length. Never shown as text.
 */

const l = (text: string) => ({ en: text, ar: text })
const hoursAgo = (h: number) => new Date(Date.now() - h * 3600000).toISOString()

const serviceNames = ['Register a trademark', 'Registration of private joint stock company', 'Registering a patent', 'Enquire about a commercial agency']

export function placeholderApplications(count = 4): ApplicationSummary[] {
  return Array.from({ length: count }, (_, i) => ({
    id: `placeholder-${i}`,
    referenceNumber: 'APP-2026-000000',
    serviceId: `placeholder-${i}`,
    serviceName: l(serviceNames[i % serviceNames.length]),
    status: 'UnderReview',
    paymentStatus: 'NotRequired',
    currency: 'AED',
    submittedAt: hoursAgo(24 * (i + 1)),
    updatedAt: hoursAgo(24 * (i + 1)),
  }))
}

export function placeholderNotifications(count = 5): NotificationItem[] {
  // Two today, the rest this week: the page draws its day groups as it will with real data.
  return Array.from({ length: count }, (_, i) => ({
    id: `placeholder-${i}`,
    type: 'UnderReview',
    title: l('Your application is under review'),
    body: l('We received your application and a reviewer is checking it. We will let you know when it moves on.'),
    referenceNumber: 'APP-2026-000000',
    createdAt: hoursAgo(i < 2 ? 0.5 + i : 24 * (i + 1)),
    readAt: hoursAgo(0),
  }))
}
