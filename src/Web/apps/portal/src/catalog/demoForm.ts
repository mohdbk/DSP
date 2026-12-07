import type { ApplicationForm } from '@dsp/shared'
import { sampleForm } from './sampleForm'

/** /dev/form-demo: the sample application plus one field per remaining widget type, so every AEGOV widget renders. */
export const demoForm: ApplicationForm = {
  schema: {
    ...sampleForm.schema,
    properties: {
      ...(sampleForm.schema.properties as Record<string, unknown>),
      emiratesId: { type: 'string', pattern: '^784-[0-9]{4}-[0-9]{7}-[0-9]$' },
      mobile: { type: 'string', pattern: '^\\+9715[0-9]{8}$' },
      appointmentTime: { type: 'string', format: 'time' },
      meetingAt: { type: 'string', format: 'date-time' },
      satisfaction: { type: 'integer', minimum: 1, maximum: 10, default: 8 },
      website: { type: 'string', format: 'uri' },
      favouriteColour: { type: 'string' },
      pin: { type: 'string', minLength: 4 },
      children: { type: 'integer', minimum: 0, maximum: 10 },
      interests: { type: 'array', uniqueItems: true, items: { type: 'string', enum: ['art', 'science', 'sport'] } },
      attachment: { type: 'string' },
    },
  },
  uiSchema: {
    ...sampleForm.uiSchema,
    'ui:order': ['*'],
    emiratesId: { 'ui:widget': 'emiratesId', 'ui:title': { en: 'Emirates ID', ar: 'رقم الهوية الإماراتية' } },
    mobile: { 'ui:widget': 'contactNumber', 'ui:title': { en: 'Mobile number', ar: 'رقم الهاتف المتحرك' } },
    appointmentTime: { 'ui:title': { en: 'Preferred time', ar: 'الوقت المفضل' } },
    meetingAt: { 'ui:title': { en: 'Meeting date and time', ar: 'تاريخ ووقت الاجتماع' } },
    satisfaction: { 'ui:widget': 'range', 'ui:title': { en: 'Satisfaction', ar: 'مستوى الرضا' } },
    website: { 'ui:title': { en: 'Website', ar: 'الموقع الإلكتروني' } },
    favouriteColour: { 'ui:widget': 'color', 'ui:title': { en: 'Colour', ar: 'اللون' } },
    pin: { 'ui:widget': 'password', 'ui:title': { en: 'PIN', ar: 'الرقم السري' } },
    children: { 'ui:widget': 'updown', 'ui:title': { en: 'Number of children', ar: 'عدد الأبناء' } },
    interests: { 'ui:widget': 'checkboxes', 'ui:title': { en: 'Interests', ar: 'الاهتمامات' }, 'ui:enumNames': { en: ['Art', 'Science', 'Sport'], ar: ['الفن', 'العلوم', 'الرياضة'] } },
    attachment: { 'ui:widget': 'file', 'ui:title': { en: 'Attachment', ar: 'مرفق' }, 'ui:options': { accept: '.pdf,.jpg,.png' } },
  },
}
