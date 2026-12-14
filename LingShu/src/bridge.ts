import { type Desk, type Person, model, seeds, loadLibrary, upgradeDesk } from './data'
type Reply = { id: string; error?: string; value: unknown }
type Bridge = {
  postMessage: (data: unknown) => void
  addEventListener: (type: string, listener: (e: MessageEvent<Reply>) => void) => void
}
const web = (window as unknown as { chrome?: { webview?: Bridge } }).chrome?.webview
const jobs = new Map<string, (r: Reply) => void>()
web?.addEventListener('message', ({ data }) => {
  jobs.get(data.id)?.(data)
  jobs.delete(data.id)
})
export function call<T = unknown>(
  type: string,
  args: unknown = {},
  id: string = crypto.randomUUID(),
): Promise<T> {
  return new Promise((resolve, reject) => {
    if (!web) {
      if (type === 'profiles') {
        const p = model()
        resolve({ profiles: [p], active: p.Id, port: 18181, running: false } as T)
        return
      }
      reject(Error('请在灵枢桌面版中使用此功能。'))
      return
    }
    jobs.set(id, (r) => (r.error ? reject(Error(r.error)) : resolve(r.value as T)))
    web.postMessage({ type, id, args })
  })
}
export const failText = (e: unknown) => (e instanceof Error ? e.message : String(e))
export async function png(source: string) {
  const img = new Image()
  img.src = source
  await img.decode()
  const cn = document.createElement('canvas')
  const ratio = Math.min(1, 1800 / Math.max(img.naturalHeight, img.naturalWidth))
  cn.width = Math.round(img.naturalWidth * ratio)
  cn.height = Math.round(img.naturalHeight * ratio)
  cn.getContext('2d')!.drawImage(img, 0, 0, cn.width, cn.height)
  return cn.toDataURL('image/png').split(',')[1]
}
let db: IDBDatabase
type Meta = Omit<Desk, 'people'> & { order: string[] }
export async function loadDesk() {
  await loadLibrary()
  return upgradeDesk(await readDesk())
}
function readDesk() {
  return new Promise<Desk>((resolve, reject) => {
    const r = indexedDB.open('lingshu-works', 1)
    r.onupgradeneeded = () => r.result.createObjectStore('records')
    r.onerror = () => reject(r.error)
    r.onsuccess = () => {
      db = r.result
      const t = db.transaction('records', 'readonly'),
        store = t.objectStore('records')
      const m = store.get('desk')
      t.onabort = () => reject(t.error)
      m.onsuccess = () => {
        if (!m.result) {
          resolve(seeds())
          return
        }
        const { order, ...meta } = m.result as Meta
        const rows = order.map((id) => store.get(id))
        t.oncomplete = () => {
          const people = rows.map((r) => r.result as Person)
          if (!people.length || people.some((p) => !p) || !people.some((p) => p.id === meta.current))
            reject(Error('无法读取人物库'))
          else resolve({ ...meta, people })
        }
      }
    }
  })
}
let persisted: Desk | undefined
export function saveDesk(d: Desk) {
  return new Promise<void>((resolve, reject) => {
    const t = db.transaction('records', 'readwrite', { durability: 'strict' }),
      s = t.objectStore('records')
    const { people, ...meta } = d
    const previous = new Map(persisted?.people.map((p) => [p.id, p]))
    for (const p of people) if (previous.get(p.id) !== p) s.put(p, p.id)
    s.put({ ...meta, order: people.map((p) => p.id) }, 'desk')
    t.oncomplete = () => {
      persisted = d
      resolve()
    }
    t.onabort = () => {
      persisted = undefined
      reject(t.error)
    }
  })
}
