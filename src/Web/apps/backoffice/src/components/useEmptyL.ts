import { useLocale, type L } from '@/shared'

/** Empty localised value with every enabled language present. */
export function useEmptyL(): () => L {
  const { languages } = useLocale()
  return () => Object.fromEntries(languages.map((x) => [x.code, '']))
}
