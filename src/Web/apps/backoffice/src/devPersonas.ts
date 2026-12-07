import type { DevPersona } from '@/shared'
import { P } from './access/permissions'

export const DEV_TOKEN_KEY = 'dsp.backoffice.devToken'

/** Every permission code: the back office's map (Dsp.Contracts/Access/Permissions.cs) plus codes it does not use itself. */
const ALL_PERMISSIONS = [...Object.values(P), 'notifications.manage']

/** Test staff for development sign-in (VITE_AUTH_MODE=dev). */
export const backofficePersonas: DevPersona[] = [
  {
    id: 'officer',
    label: { en: 'Officer One', ar: 'الموظف الأول' },
    description: { en: 'Officer: dashboard, applications, task inbox, documents, payments', ar: 'موظف: لوحة المعلومات والطلبات وصندوق المهام والمستندات والمدفوعات' },
    body: {
      kind: 'staff',
      sub: 'officer@dsp.local',
      name: 'Officer One',
      nameAr: 'الموظف الأول',
      roles: ['officer'],
      permissions: ['dashboard.view', 'applications.view', 'tasks.view', 'tasks.work', 'documents.view', 'payments.view'],
    },
  },
  {
    id: 'admin',
    label: { en: 'Platform Admin', ar: 'مدير المنصة' },
    description: { en: 'Administrator: all permissions', ar: 'مسؤول: جميع الصلاحيات' },
    body: { kind: 'staff', sub: 'admin@dsp.local', name: 'Platform Admin', nameAr: 'مدير المنصة', roles: ['platform-admin', 'officer'], permissions: ALL_PERMISSIONS },
  },
  {
    id: 'no-access',
    label: { en: 'Staff without roles', ar: 'موظف بدون أدوار' },
    description: { en: 'Signed in, no permissions: shows the access-denied states', ar: 'مسجّل الدخول بدون صلاحيات: لعرض حالات رفض الوصول' },
    body: { kind: 'staff', sub: 'nobody@dsp.local', name: 'New Staff', nameAr: 'موظف جديد', roles: [], permissions: [] },
  },
]
