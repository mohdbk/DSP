import type { ImgHTMLAttributes } from 'react'
import { logoFor } from './brand'
import { useDarkMode } from './theme'
import { cn } from './utils'

/**
 * Ministry logo for the current UI language: Arabic logo when `lang` is "ar", English logo otherwise.
 * `variant="white"` for always-dark surfaces; `variant="auto"` (default) switches to the white logo while
 * the dark appearance is on. Alt text comes from the app's localization resources. Never mirrored.
 */
export function BrandLogo({ lang, alt, variant = 'auto', className, ...props }: { lang: string; alt: string; variant?: 'color' | 'white' | 'auto' } & Omit<ImgHTMLAttributes<HTMLImageElement>, 'src' | 'alt'>) {
  const dark = useDarkMode()
  const resolved = variant === 'auto' ? (dark ? 'white' : 'color') : variant
  return <img {...props} src={logoFor(lang, resolved)} alt={alt} className={cn('w-auto', className)} />
}
