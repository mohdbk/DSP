#!/usr/bin/env node
/**
 * UI standards guard (docs/frontend-standards.md). No dependencies.
 *
 * Rules are scoped per app (frontend-standards §1):
 *  - AEGOV scope: apps/portal/src, packages/ui/src, packages/shared/src (citizen portal + its shared packages)
 *      forbidden UI libraries (React Aria/Stately, Radix, shadcn, MUI, Chakra, Mantine, Headless UI, Ariakit, Base UI...),
 *      non-Phosphor icon libraries, inline <svg> icons (allow-list: data graphics / brand marks), raw interactive
 *      elements (<button|input|select|textarea|dialog|details>; tables allowed), Tailwind arbitrary values,
 *      default Tailwind palettes, physical direction utilities, text-4xl+, hex colours and inline style in TSX,
 *      bilingual logo files.
 *      The portal never imports the shadcn kit (@dsp/ui/kit): it is AEGOV-only.
 *  - Kit scope: packages/ui/src/kit (the back office's shadcn/ui on Radix, kept in the shared package)
 *      Radix, raw elements and arbitrary values allowed; UI libraries other than Radix, non-Phosphor icons, default
 *      Tailwind palettes, hex colours and physical direction utilities forbidden.
 *  - Back office scope: apps/backoffice/src (shadcn/ui on Radix)
 *      @radix-ui/* / radix-ui and src/components/ui are allowed; forbidden: React Aria, MUI, Chakra, Mantine,
 *      Headless UI, Ariakit, non-Phosphor icon libraries (incl. lucide-react), AEGOV components outside the citizen
 *      form preview (files under a preview/ or citizen-preview/ folder, or files importing SchemaForm from @dsp/ui),
 *      default Tailwind palettes, hex colours outside the theme CSS, physical direction utilities, bilingual logos.
 *
 * Usage: node scripts/check-ui.mjs [--verbose]
 */
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join, relative, sep } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(fileURLToPath(new URL('.', import.meta.url)), '..')
const verbose = process.argv.includes('--verbose')

/** Icon libraries other than Phosphor (every app: Phosphor only). */
const ICON_LIBS = [
  'lucide-react', 'lucide', 'react-icons', '@heroicons', '@tabler/icons-react', '@tabler/icons', '@fortawesome', 'react-feather',
  '@mui/icons-material', '@radix-ui/react-icons', '@iconify', '@iconify-icon', 'phosphor-react', '@remixicon', 'remixicon',
  'ionicons', '@primer/octicons-react', '@carbon/icons-react', 'react-bootstrap-icons', 'bootstrap-icons', '@ant-design/icons',
]
/** UI libraries forbidden everywhere. */
const UI_LIBS_ALL = [
  'react-aria-components', 'react-aria', '@react-aria', '@react-stately', 'react-stately', 'tailwindcss-react-aria-components',
  '@headlessui', '@mui', '@chakra-ui', '@mantine', '@ariakit', 'antd', 'react-bootstrap',
]
/** Additionally forbidden in the AEGOV scope (the back office is built on them). */
const UI_LIBS_AEGOV_ONLY = ['@radix-ui', 'radix-ui', 'shadcn', '@base-ui', '@base-ui-components']
/** Bilingual logo files must not be used: the apps show the Arabic or English logo by language (BrandLogo). */
const FORBIDDEN_ASSETS = ['moet-horizontal-bilingual', 'moet-vertical-bilingual']

/** AEGOV scope: files allowed to use `style={{` (computed geometry only). */
const STYLE_ALLOW = []
/**
 * AEGOV scope: files allowed to render raw interactive elements. Cards.tsx: LinkCard's `onClick` title is a <button>
 * stretched over the card (choosing in place, e.g. the entity type picker); AEGOV has no stretched-button component.
 */
const RAW_ALLOW = ['packages/ui/src/Cards.tsx']
/** AEGOV scope: files allowed to draw inline <svg> (data graphics and brand marks, never icons). */
const SVG_ALLOW = ['packages/ui/src/ProgressRing.tsx']
/** Back office: CSS files that hold the theme (hex allowed there). */
const BO_THEME_CSS = /^apps\/backoffice\/src\/(?:index|theme|globals|app)\.css$/

const NON_AEGOV_PALETTES = 'gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|violet|rose'
const COLOR_UTIL = 'bg|text|border(?:-[xyseblrt])?|ring|ring-offset|fill|stroke|from|via|to|outline|divide|decoration|shadow|accent|caret|placeholder|inset-ring|inset-shadow'

const rules = {
  forbiddenImport: { label: 'forbidden UI library import', hits: [] },
  iconLib: { label: 'non-Phosphor icon library', hits: [] },
  aegovInBackoffice: { label: 'AEGOV component in the back office (only the citizen-form preview may use AEGOV)', hits: [] },
  inlineSvg: { label: 'inline <svg> icon (use Phosphor via @dsp/ui icons)', hits: [] },
  rawElement: { label: 'raw interactive element', hits: [] },
  arbitrary: { label: 'Tailwind arbitrary value/property/variant', hits: [] },
  palette: { label: 'non-AEGOV colour palette', hits: [] },
  physical: { label: 'physical direction utility', hits: [] },
  bigText: { label: 'text size >= text-4xl', hits: [] },
  hex: { label: 'hex colour', hits: [] },
  inlineStyle: { label: 'inline style={{', hits: [] },
  gridBase: { label: 'responsive grid without a base column track (add grid-cols-1, or a min()-based track, so phones cannot overflow)', hits: [] },
}

function walk(dir, out = []) {
  let names
  try {
    names = readdirSync(dir)
  } catch {
    return out
  }
  for (const name of names) {
    if (name === 'node_modules' || name === 'dist') continue
    const p = join(dir, name)
    if (statSync(p).isDirectory()) walk(p, out)
    else if (/\.(tsx?|mjs|css)$/.test(name) && !name.endsWith('.d.ts')) out.push(p)
  }
  return out
}

const SCOPES = [
  { scope: 'aegov', dir: 'apps/portal/src' },
  { scope: 'aegov', dir: 'packages/ui/src' },
  { scope: 'aegov', dir: 'packages/shared/src' },
  { scope: 'kit', dir: 'packages/ui/src/kit' },
  { scope: 'backoffice', dir: 'apps/backoffice/src' },
]
const files = SCOPES.flatMap(({ scope, dir }) => walk(join(root, dir)).map((file) => ({ file, scope })))

const reArbValue = /^(?:[\w-]+:)*!?-?[a-z][\w-]*-\[[^\]]+\]!?$/ // w-[…], grid-cols-[…], content-[""]
const reArbProp = /^(?:[\w-]+:)*\[[a-z-]+:[^\]]+\]$/ // [scrollbar-width:thin]
const reArbVariant = /\[[&@][^\]]*\]:|(?:^|:)(?:data|aria|group|peer|has|in|not|supports)-\[[^\]]+\]:/ // [&_x]:, data-[x]:
const rePalette = new RegExp(`^(?:[\\w-]+:)*!?(?:${COLOR_UTIL})-(?:(?:${NON_AEGOV_PALETTES})-\\d{2,3}|white|black)(?:\\/\\d+)?!?$`)
const rePhysical = /^(?:[\w-]+:)*!?-?(?:m[lr]|p[lr]|left|right|scroll-m[lr]|scroll-p[lr])-|^(?:[\w-]+:)*text-(?:left|right)$|^(?:[\w-]+:)*rounded-(?:[lr]|tl|tr|bl|br)(?:-|$)|^(?:[\w-]+:)*border-[lr](?:-|$)/
/** Centering (`left-1/2` / `left-[50%]` + translate) is symmetric, not a direction. */
const reCentering = /^(?:[\w-]+:)*!?left-(?:1\/2|\[50%\])$/
const reBigText = /^(?:[\w-]+:)*text-(?:[4-9]xl)$/
const reHex = /#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3})(?![\w-])/

function stringLiterals(src) {
  const out = []
  const re = /(['"`])((?:\\.|(?!\1)[^\\\n])*)\1/g
  let m
  while ((m = re.exec(src))) out.push({ text: m[2], index: m.index })
  return out
}

const lineOf = (src, index) => src.slice(0, index).split('\n').length
const matches = (spec, list) => list.some((p) => spec === p || spec.startsWith(`${p}/`))

for (const { file, scope } of files) {
  const rel = relative(root, file).split(sep).join('/')
  if (scope === 'aegov' && rel.startsWith('packages/ui/src/kit/')) continue // checked once, under the kit scope
  const src = readFileSync(file, 'utf8')
  const isTsx = file.endsWith('.tsx')
  const isCss = file.endsWith('.css')
  const inUi = rel.startsWith('packages/ui/')
  const hit = (rule, index, detail) => rules[rule].hits.push(`${rel}:${lineOf(src, index)}  ${detail}`)

  if (isCss) {
    // CSS: only the back office's hex rule applies (AEGOV-scope CSS is the shared theme itself).
    if (scope === 'backoffice' && !BO_THEME_CSS.test(rel)) {
      for (const m of src.matchAll(new RegExp(reHex.source, 'g'))) hit('hex', m.index, m[0])
    }
    continue
  }

  const imports = [...src.matchAll(/(?:from\s+|import\s*\(\s*|import\s+|require\(\s*)['"]([^'"]+)['"]/g)]
  for (const m of imports) {
    const spec = m[1]
    if (matches(spec, ICON_LIBS)) hit('iconLib', m.index, spec)
    else if (matches(spec, UI_LIBS_ALL) || (scope === 'aegov' && (matches(spec, UI_LIBS_AEGOV_ONLY) || spec.startsWith('@dsp/ui/kit')))) hit('forbiddenImport', m.index, spec)
    if (FORBIDDEN_ASSETS.some((a) => spec.includes(a))) hit('forbiddenImport', m.index, spec)
  }

  if (scope === 'backoffice') {
    const isPreview = /\/(?:preview|citizen-preview)\//.test(rel)
    const importsSchemaForm = /import\s*\{[^}]*\bSchemaForm\b[^}]*\}\s*from\s*['"]@dsp\/ui['"]/.test(src)
    if (!isPreview && !importsSchemaForm) {
      for (const m of imports) if (m[1] === '@aegov/designsystem-react' || m[1].startsWith('@aegov/designsystem-react/')) hit('aegovInBackoffice', m.index, m[1])
    }
  }

  if (scope === 'aegov' && isTsx) {
    if (!RAW_ALLOW.includes(rel)) for (const m of src.matchAll(/<(button|input|select|textarea|dialog|details)[\s>/]/g)) hit('rawElement', m.index, `<${m[1]}>`)
    if (!STYLE_ALLOW.includes(rel)) for (const m of src.matchAll(/style=\{\{/g)) hit('inlineStyle', m.index, 'style={{')
    if (!SVG_ALLOW.includes(rel)) for (const m of src.matchAll(/<svg[\s>]/g)) hit('inlineSvg', m.index, '<svg>')
  }

  for (const lit of stringLiterals(src)) {
    if (isTsx || scope === 'backoffice') {
      const hx = reHex.exec(lit.text)
      if (hx && !/^(?:https?:|\/)/.test(lit.text)) hit('hex', lit.index, hx[0])
    }
    if (!/[a-z]-|:/.test(lit.text)) continue
    // Portal grids: a breakpoint column count (md:grid-cols-2) without a base track lets the implicit column grow to the
    // widest unbreakable content on phones (the home page once scrolled sideways at 2,147 px).
    if (scope === 'aegov' && isTsx) {
      const tokens = lit.text.split(/\s+/)
      if (tokens.includes('grid') && tokens.some((tk) => /^(?:sm|md|lg|xl|2xl):grid-cols-/.test(tk)) && !tokens.some((tk) => /^grid-cols-/.test(tk)))
        hit('gridBase', lit.index, lit.text.slice(0, 80))
    }
    for (const token of lit.text.split(/\s+/)) {
      if (!token) continue
      if (scope === 'aegov') {
        if (reArbValue.test(token) || reArbProp.test(token)) hit('arbitrary', lit.index, token)
        else if (!inUi && reArbVariant.test(token)) hit('arbitrary', lit.index, token)
        if (reBigText.test(token)) hit('bigText', lit.index, token)
      }
      if (rePalette.test(token)) hit('palette', lit.index, token)
      if (rePhysical.test(token) && !reCentering.test(token)) hit('physical', lit.index, token)
    }
  }
}

let total = 0
for (const r of Object.values(rules)) {
  total += r.hits.length
  if (r.hits.length) {
    console.log(`\n✖ ${r.label}: ${r.hits.length}`)
    for (const h of verbose ? r.hits : r.hits.slice(0, 15)) console.log(`   ${h}`)
    if (!verbose && r.hits.length > 15) console.log(`   … ${r.hits.length - 15} more (--verbose)`)
  }
}
if (total) {
  console.log(`\ncheck-ui: ${total} problem(s) in ${files.length} files. See docs/frontend-standards.md.`)
  process.exit(1)
}
console.log(`check-ui: OK (${files.length} files)`)
