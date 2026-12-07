/** Join class names (no merging: AEGOV hosts are styled with plain utilities). */
export function cn(...classes: Array<string | false | null | undefined>): string {
  return classes.filter(Boolean).join(' ')
}
