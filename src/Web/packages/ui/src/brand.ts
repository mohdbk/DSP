import logoAr from '../assets/brand/moet-horizontal-ar.svg'
import logoArWhite from '../assets/brand/moet-horizontal-ar-white.svg'
import logoEn from '../assets/brand/moet-horizontal-en.svg'
import logoEnWhite from '../assets/brand/moet-horizontal-en-white.svg'
import icon192 from '../assets/brand/moet-icon-192.png'
import icon32 from '../assets/brand/moet-icon-32.png'

/** Official Ministry of Economy and Tourism logo files (bundled by Vite). Never mirror logos in RTL. */
export const brand = {
  logo: { ar: { color: logoAr, white: logoArWhite }, en: { color: logoEn, white: logoEnWhite } },
  icon32,
  icon192,
}

/** Arabic logo for Arabic, English logo for every other language. */
export function logoFor(lang: string, variant: 'color' | 'white' = 'color'): string {
  return (lang === 'ar' ? brand.logo.ar : brand.logo.en)[variant]
}
