import { createElement, Fragment, useCallback, useMemo, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import type { L } from '../api/types'
import { useCurrencyConfig } from './currencies'
import { dirOf, useLanguageConfig } from './languages'

/** Text of a localised value for `lang`: current, then default language, then English, then the first non-empty. */
export function pickL(value: L | null | undefined, lang: string, fallback: string): string {
  if (!value) return ''
  return value[lang] || value[fallback] || value.en || Object.values(value).find((v) => !!v) || ''
}

/** Language helpers for N languages: localised values, Intl formatting (AEGOV date/currency patterns), switching. */
export function useLocale() {
  const { t, i18n } = useTranslation()
  const config = useLanguageConfig()
  const currencyConfig = useCurrencyConfig()
  const lang = i18n.language
  /** BCP 47 locale for Intl (language + UAE region). */
  const locale = `${lang}-AE`
  const dir = dirOf(lang)

  const l = useCallback((value: L | null | undefined) => pickL(value, lang, config.default), [lang, config.default])

  const fmt = useMemo(
    () => ({
      // AEGOV date pattern: "11 November 2026"
      dateTime: new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric', hour: 'numeric', minute: '2-digit', numberingSystem: 'latn' }),
      date: new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric', numberingSystem: 'latn' }),
      number: new Intl.NumberFormat(locale, { numberingSystem: 'latn' }),
    }),
    [locale],
  )

  const formatDateTime = useCallback(
    (iso: string | undefined | null) => {
      if (!iso) return ''
      const d = new Date(iso)
      return Number.isNaN(d.getTime()) ? iso : fmt.dateTime.format(d)
    },
    [fmt],
  )

  /** ISO timestamps and plain YYYY-MM-DD dates (the latter without timezone shifts). */
  const formatDate = useCallback(
    (iso: string | undefined | null) => {
      if (!iso) return ''
      const plain = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso)
      const d = plain ? new Date(Number(plain[1]), Number(plain[2]) - 1, Number(plain[3])) : new Date(iso)
      return Number.isNaN(d.getTime()) ? iso : fmt.date.format(d)
    },
    [fmt],
  )

  const formatNumber = useCallback((n: number) => fmt.number.format(n), [fmt])

  /** Locale-aware list ("Website, Smart app" / "الموقع، التطبيق"). */
  const formatList = useCallback((items: string[]) => new Intl.ListFormat(locale, { style: 'short', type: 'unit' }).format(items.filter(Boolean)), [locale])

  /**
   * AEGOV currency pattern ("AED 1,500" / "1,500 درهم"): the unit and decimals come from the currency settings (back office →
   * Localization → Currencies), the order from the `common.money` text of the language. No currency (or an
   * empty one) means the default currency; an unknown code is shown as is. Whole amounts have no decimals.
   */
  const moneyParts = useCallback(
    (amount: number, currency?: string | null) => {
      const code = (currency || currencyConfig.default || '').toUpperCase()
      const info = currencyConfig.currencies.find((c) => c.code === code)
      const decimals = info?.decimals ?? 2
      const n = new Intl.NumberFormat(locale, { minimumFractionDigits: Number.isInteger(amount) ? 0 : decimals, maximumFractionDigits: decimals, numberingSystem: 'latn' }).format(amount)
      const unit = (info && (info.units[lang] || info.units[config.default])) || code
      const name = (info && (info.names[lang] || info.names[config.default])) || unit
      return { n, unit, name, symbol: info?.symbol || undefined }
    },
    [locale, currencyConfig, lang, config.default],
  )

  /** Plain text (toasts, labels, emails, `title`/`aria-label`): always the unit text, never the sign. */
  const formatMoney = useCallback(
    (amount: number, currency?: string | null) => {
      if (!amount) return t('common.free')
      const { n, unit } = moneyParts(amount, currency)
      return unit ? t('common.money', { amount: n, unit }) : n
    },
    [t, moneyParts],
  )

  /**
   * A translated text with React nodes in its placeholders, e.g. tNode('card.fromFee', { amount: <Money/> }). The text keeps
   * the language's own word order.
   */
  const tNode = useCallback(
    (key: string, nodes: Record<string, ReactNode>, options: Record<string, unknown> = {}): ReactNode => {
      const names = Object.keys(nodes)
      const marks = Object.fromEntries(names.map((name, i) => [name, `\u0001${i}\u0002`]))
      const text = t(key, { ...options, ...marks }) as string
      const parts = text.split(/\u0001(\d+)\u0002/)
      return createElement(Fragment, null, ...parts.map((part, i) => (i % 2 === 1 ? createElement(Fragment, { key: i }, nodes[names[Number(part)]]) : part)))
    },
    [t],
  )

  /**
   * An amount for the screen: like formatMoney, but a currency with a sign (the UAE dirham sign) shows the sign instead of
   * the unit text. CBUAE guideline (v1.0): the sign is always to the LEFT of the number, in every language, with a space,
   * at the numerals' height, baseline and weight, and never together with "AED". So the pair is an isolated left-to-right
   * group whatever the page direction; screen readers read the currency's name from the sign's label.
   */
  const money = useCallback(
    (amount: number, currency?: string | null): ReactNode => {
      if (!amount) return t('common.free')
      const { n, unit, symbol, name } = moneyParts(amount, currency)
      if (!symbol) return unit ? t('common.money', { amount: n, unit }) : n
      return createElement(
        'span',
        { dir: 'ltr', className: 'dsp-money' },
        createElement('span', { className: 'dsp-currency-symbol', role: 'img', 'aria-label': name || unit }, symbol),
        '\u00A0',
        n,
      )
    },
    [t, moneyParts],
  )

  /** Full name of a currency in the reader's language ("UAE dirham"); the code when unknown. */
  const currencyName = useCallback(
    (code?: string | null) => {
      const c = (code || currencyConfig.default || '').toUpperCase()
      const info = currencyConfig.currencies.find((x) => x.code === c)
      return (info && pickL(info.names, lang, config.default)) || c
    },
    [currencyConfig, lang, config.default],
  )

  const setLanguage = useCallback((code: string) => void i18n.changeLanguage(code), [i18n])

  /** With exactly two languages: switch to the other one. */
  const toggleLanguage = useCallback(() => {
    const other = config.languages.find((x) => x.code !== lang)
    if (other) void i18n.changeLanguage(other.code)
  }, [config.languages, i18n, lang])

  return { t, lang, locale, dir, languages: config.languages, defaultLanguage: config.default, requiredLanguages: config.required, l, formatDate, formatDateTime, formatNumber, formatList, formatMoney, money, tNode, currencyName, defaultCurrency: currencyConfig.default, currencies: currencyConfig.currencies, setLanguage, toggleLanguage }
}
