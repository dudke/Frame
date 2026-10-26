import { request, download } from '@/api/Common/client'
export interface ServiceFileEntry { name: string; path: string; isDirectory: boolean; type: string; size: number | string }
const endpoint = '/configuration/service-files'
export const serviceFilesApi = {
  list: (path: string, signal?: AbortSignal) => request<ServiceFileEntry[]>(endpoint + '?path=' + encodeURIComponent(path), { signal }),
  download: (path: string, name: string) => download(endpoint + '/download?path=' + encodeURIComponent(path), name),
}
