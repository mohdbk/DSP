import type { ApplicationForm } from '@dsp/shared'

/** Sample application form (JSON Schema draft-07 + bilingual UI schema). Used by the mock catalogue and /dev/form-demo. */
export const sampleForm: ApplicationForm = {
  schema: {
    type: 'object',
    required: ['studentName', 'studentNumber', 'dateOfBirth', 'certificateType', 'country', 'guardian', 'declaration'],
    properties: {
      studentName: { type: 'string', minLength: 3, maxLength: 120 },
      studentNumber: { type: 'string', pattern: '^[0-9]{6,12}$' },
      dateOfBirth: { type: 'string', format: 'date' },
      certificateType: { type: 'string', enum: ['secondary', 'diploma', 'bachelor'] },
      country: { type: 'string', enum: ['AE', 'SA', 'EG', 'JO', 'IN', 'GB', 'OTHER'] },
      graduationYear: { type: 'integer', minimum: 1980, maximum: 2026 },
      deliveryMethod: { type: 'string', enum: ['email', 'pickup'], default: 'email' },
      guardian: {
        type: 'object',
        required: ['name', 'phone'],
        properties: {
          name: { type: 'string', minLength: 3 },
          phone: { type: 'string', pattern: '^\\+?[0-9]{9,15}$' },
          email: { type: 'string', format: 'email' },
        },
      },
      siblings: {
        type: 'array',
        maxItems: 5,
        items: {
          type: 'object',
          required: ['name'],
          properties: {
            name: { type: 'string' },
            school: { type: 'string' },
          },
        },
      },
      notes: { type: 'string', maxLength: 1000 },
      declaration: { type: 'boolean', const: true },
    },
  },
  uiSchema: {
    'ui:order': ['studentName', 'studentNumber', 'dateOfBirth', 'certificateType', 'country', 'graduationYear', 'deliveryMethod', 'guardian', 'siblings', 'notes', 'declaration'],
    studentName: { 'ui:title': { en: 'Student full name', ar: 'اسم الطالب الكامل' }, 'ui:description': { en: 'As shown on the passport', ar: 'كما هو مدون في جواز السفر' } },
    studentNumber: { 'ui:title': { en: 'Student number', ar: 'رقم الطالب' }, 'ui:placeholder': { en: '6 to 12 digits', ar: 'من 6 إلى 12 رقماً' } },
    dateOfBirth: { 'ui:title': { en: 'Date of birth', ar: 'تاريخ الميلاد' } },
    certificateType: {
      'ui:title': { en: 'Certificate type', ar: 'نوع الشهادة' },
      'ui:enumNames': { en: ['Secondary school', 'Diploma', 'Bachelor degree'], ar: ['الثانوية العامة', 'الدبلوم', 'البكالوريوس'] },
    },
    country: {
      'ui:title': { en: 'Country of study', ar: 'بلد الدراسة' },
      'ui:enumNames': {
        en: ['United Arab Emirates', 'Saudi Arabia', 'Egypt', 'Jordan', 'India', 'United Kingdom', 'Other'],
        ar: ['الإمارات العربية المتحدة', 'السعودية', 'مصر', 'الأردن', 'الهند', 'المملكة المتحدة', 'أخرى'],
      },
    },
    graduationYear: { 'ui:title': { en: 'Graduation year', ar: 'سنة التخرج' } },
    deliveryMethod: {
      'ui:widget': 'radio',
      'ui:title': { en: 'Certificate delivery', ar: 'طريقة استلام الشهادة' },
      'ui:enumNames': { en: ['By email', 'Pick up from service centre'], ar: ['عبر البريد الإلكتروني', 'الاستلام من مركز الخدمة'] },
    },
    guardian: {
      'ui:title': { en: 'Guardian', ar: 'ولي الأمر' },
      name: { 'ui:title': { en: 'Guardian name', ar: 'اسم ولي الأمر' } },
      phone: { 'ui:title': { en: 'Mobile number', ar: 'رقم الهاتف المتحرك' }, 'ui:options': { inputType: 'tel' }, 'ui:placeholder': '+9715XXXXXXXX' },
      email: { 'ui:title': { en: 'Email', ar: 'البريد الإلكتروني' } },
    },
    siblings: {
      'ui:title': { en: 'Siblings in public schools', ar: 'الإخوة في المدارس الحكومية' },
      'ui:description': { en: 'Optional. Add up to 5.', ar: 'اختياري. أضف حتى 5.' },
      items: {
        name: { 'ui:title': { en: 'Name', ar: 'الاسم' } },
        school: { 'ui:title': { en: 'School', ar: 'المدرسة' } },
      },
    },
    notes: { 'ui:widget': 'textarea', 'ui:title': { en: 'Notes', ar: 'ملاحظات' } },
    declaration: { 'ui:title': { en: 'I confirm that the information provided is correct', ar: 'أقر بأن المعلومات المقدمة صحيحة' } },
  },
}
