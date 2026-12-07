import { catalogApi, useAsync, useLocale, type Topic } from '@dsp/shared'

/**
 * Service categories (catalogue topics). Representatives are authorised per category; an empty list means all categories.
 */
export function useServiceCategories(): { categories: Topic[]; describe: (slugs: string[] | undefined) => string } {
  const { t, l } = useLocale()
  const topics = useAsync((signal) => catalogApi.topics(signal), 'catalog:topics')
  const categories = topics.data ?? []
  const describe = (slugs: string[] | undefined) =>
    !slugs?.length ? t('entityCatX.all') : slugs.map((s) => (categories.find((c) => c.slug === s) ? l(categories.find((c) => c.slug === s)!.name) : s)).join(', ')
  return { categories, describe }
}
