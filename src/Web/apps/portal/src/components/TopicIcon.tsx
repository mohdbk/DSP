import { IconTile, TopicGlyph, cn, type IconProps } from '@dsp/ui'
import type { ComponentType } from 'react'

/** Topic/service icon from the shared `iconFor` vocabulary (Phosphor). */
export function TopicIcon({ icon, className = 'size-6', weight }: { icon?: string; className?: string; weight?: 'regular' | 'duotone' | 'fill' }) {
  return <TopicGlyph icon={icon} className={className} weight={weight} />
}

const glyphs = new Map<string, ComponentType<IconProps>>()

/**
 * A topic icon (by name) as an icon component, for the shared cards' `icon` prop (`LinkCard`, `IconTile`, `Panel`).
 * Cached per name, so the component identity is stable across renders.
 */
export function topicIcon(icon?: string | null): ComponentType<IconProps> {
  const key = icon ?? ''
  let glyph = glyphs.get(key)
  if (!glyph) {
    glyph = function TopicIconGlyph({ className, weight }: IconProps) {
      return <TopicGlyph icon={icon} className={className} weight={weight} />
    }
    glyphs.set(key, glyph)
  }
  return glyph
}

/** Topic icon in the shared gold-tint `IconTile` (cards, topic links, mega menu). `lg` is the larger 56px chip. */
export function TopicTile({ icon, size = 'md' }: { icon?: string; size?: 'md' | 'lg' }) {
  return <IconTile icon={topicIcon(icon)} className={cn(size === 'lg' && 'size-14 [&>svg]:size-7')} />
}
