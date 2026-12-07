import type { EntityType } from '@dsp/shared'
import { useResolvedSchema } from '@dsp/ui'
import { useMemo } from 'react'

/** The entity type with reference-list fields ("x-dsp-list") of its profile schema resolved into labelled choices. */
export function useResolvedType(type: EntityType | undefined, lang: string): EntityType | undefined {
  const { schema } = useResolvedSchema(type?.profileSchema, lang)
  return useMemo(() => (type ? { ...type, profileSchema: schema as EntityType['profileSchema'] } : undefined), [type, schema])
}
