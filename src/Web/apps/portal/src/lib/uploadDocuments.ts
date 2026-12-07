import { documentsApi, type ServiceDocumentItem } from '@dsp/shared'

/** Uploads picked files for an application; returns the documents that failed and the last error. */
export async function uploadDocuments(applicationId: string, documents: ServiceDocumentItem[], files: Record<string, File | null>) {
  const failed: ServiceDocumentItem[] = []
  let lastError: unknown
  for (const doc of documents) {
    const file = files[doc.code]
    if (!file) continue
    try {
      await documentsApi.upload(applicationId, doc, file)
    } catch (err) {
      failed.push(doc)
      lastError = err
    }
  }
  return { failed, lastError }
}
