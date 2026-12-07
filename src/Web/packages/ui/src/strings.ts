/** Current UI language from <html lang> (kept in sync by @dsp/shared i18n). */
function currentLang(): string {
  return (typeof document !== 'undefined' && document.documentElement.lang) || 'en'
}

/** Built-in UI strings of the shared components (independent of the apps' i18n). */
const strings = {
  en: {
    loading: 'Loading…',
    close: 'Close',
    menu: 'Menu',
    skipToContent: 'Skip to main content',
    chooseFile: 'Choose file',
    dropFile: 'Drag and drop a file here, or',
    remove: 'Remove',
    fileTooLarge: 'The file is larger than {max}.',
    fileTypeNotAllowed: 'This file type is not allowed.',
    allowedTypes: 'Allowed: {types}. Max {max}.',
    previous: 'Previous',
    next: 'Next',
    pageOf: 'Page {page} of {pages}',
    pagination: 'Pagination',
    breadcrumbs: 'Breadcrumbs',
    selectPlaceholder: 'Select an option',
    noResults: 'No results',
    officialSite: 'An official website of the United Arab Emirates Government',
    submit: 'Submit',
    addItem: 'Add',
    moveUp: 'Move up',
    moveDown: 'Move down',
    item: 'Item {n}',
    fixErrors: 'There is a problem with the form',
    optional: '(optional)',
    copy: 'Copy',
    clear: 'Clear',
    key: 'Key',
    unsupported: 'This field cannot be displayed.',
    yes: 'Yes',
    no: 'No',
    notProvided: 'Not provided',
    dateFormat: 'DD/MM/YYYY',
    dateHint: 'For example, 27/03/2007',
    chooseDate: 'Choose a date from the calendar',
  },
  ar: {
    loading: 'جارٍ التحميل…',
    close: 'إغلاق',
    menu: 'القائمة',
    skipToContent: 'انتقل إلى المحتوى الرئيسي',
    chooseFile: 'اختر ملفاً',
    dropFile: 'اسحب الملف وأفلته هنا، أو',
    remove: 'إزالة',
    fileTooLarge: 'حجم الملف أكبر من {max}.',
    fileTypeNotAllowed: 'نوع الملف غير مسموح به.',
    allowedTypes: 'المسموح: {types}. الحد الأقصى {max}.',
    previous: 'السابق',
    next: 'التالي',
    pageOf: 'الصفحة {page} من {pages}',
    pagination: 'التنقل بين الصفحات',
    breadcrumbs: 'مسار التنقل',
    selectPlaceholder: 'اختر خياراً',
    noResults: 'لا توجد نتائج',
    officialSite: 'موقع رسمي تابع لحكومة دولة الإمارات العربية المتحدة',
    submit: 'إرسال',
    addItem: 'إضافة',
    moveUp: 'نقل للأعلى',
    moveDown: 'نقل للأسفل',
    item: 'العنصر {n}',
    fixErrors: 'توجد مشكلة في النموذج',
    optional: '(اختياري)',
    copy: 'نسخ',
    clear: 'مسح',
    key: 'المفتاح',
    unsupported: 'لا يمكن عرض هذا الحقل.',
    yes: 'نعم',
    no: 'لا',
    notProvided: 'غير مُدخل',
    dateFormat: 'يوم/شهر/سنة',
    dateHint: 'مثال: 27/03/2007',
    chooseDate: 'اختر تاريخاً من التقويم',
  },
}

export type UiStringKey = keyof (typeof strings)['en']

export function useUiStrings() {
  const table = (strings as Record<string, (typeof strings)['en']>)[currentLang()] ?? strings.en
  return (key: UiStringKey, params?: Record<string, string | number>) =>
    table[key].replace(/\{(\w+)\}/g, (_, k: string) => String(params?.[k] ?? `{${k}}`))
}

/** File size with Intl unit formatting for any locale (e.g. "1.2 MB"). */
export function formatBytes(bytes: number, locale: string): string {
  const units = ['byte', 'kilobyte', 'megabyte', 'gigabyte'] as const
  let value = bytes
  let i = 0
  while (value >= 1024 && i < units.length - 1) {
    value /= 1024
    i++
  }
  return new Intl.NumberFormat(locale, { style: 'unit', unit: units[i], unitDisplay: 'short', maximumFractionDigits: i === 0 ? 0 : 1, numberingSystem: 'latn' }).format(value)
}
