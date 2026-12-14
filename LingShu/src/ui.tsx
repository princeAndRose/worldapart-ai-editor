import {
  createContext,
  useContext,
  useEffect,
  useRef,
  type Ref,
  type ReactNode,
  type ButtonHTMLAttributes,
} from 'react'
import { X } from 'lucide-react'
import { type Person, type Desk, type Models, type Profile, type NPC } from './data'

export const nav = ['造境', '人物志', '世界书', '提示词', '模型', '游戏联动'] as const
export const navLabels: Record<(typeof nav)[number], string> = {
  造境: '首页',
  人物志: '人物',
  世界书: '世界书',
  提示词: '提示词',
  模型: '模型',
  游戏联动: '游戏联动',
}
export type Page = (typeof nav)[number] | 'editor' | '试聊'
export type Popup =
  | '新建角色'
  | '模型方案'
  | '偏好设置'
  | '绑定'
  | '版本'
  | '角色卡'
  | '立绘'
  | '灵感改写'
  | '上下文'
  | '作品信息'
  | '游戏模板'
  | '游戏人物'
  | '游戏字段'
  | '会话记录'
  | ''

export type StudioState = {
  desk: Desk
  c: Person
  change: (d: Partial<Desk>) => void
  update: (changes: Partial<Person> | ((p: Person) => Partial<Person>)) => void
  models: Models
  model: Profile
  setModels: (data: Models) => void
  select: (id: string) => void
  page: Page
  go: (p: Page) => void
  focus: (p: Person, edit?: Page) => void
  create: (p: Person) => void
  popup: Popup
  open: (t: Popup) => void
  close: () => void
  toast: (s: string) => void
  report: (e: unknown) => void
  saved: string
  tab: string
  setTab: (t: string) => void
  importCard: () => void
  refMsg: string
  revise: (id?: string) => void
  retry: string
  setRetry: (id: string) => void
  fromNpc: (n: NPC, lang?: string) => void
  quickDraft: string
  setQuickDraft: (s: string) => void
}

export const Studio = createContext<StudioState>(null!)
export const useStudio = () => useContext(Studio)

export function Icon({
  title,
  children,
  ...rest
}: ButtonHTMLAttributes<HTMLButtonElement> & { title: string }) {
  return (
    <button
      type="button"
      aria-label={title}
      title={title}
      {...rest}
      className={'icon ' + (rest.className || '')}
    >
      {children}
    </button>
  )
}

export function Rule() {
  return <div className="rule" />
}

export function Seal({
  text,
  solid = false,
  small = false,
}: {
  text: string
  solid?: boolean
  small?: boolean
}) {
  return (
    <span className={'seal' + (solid ? ' solid' : '') + (small ? ' sm' : '')} aria-hidden="true">
      {text}
    </span>
  )
}

export function Portrait({ who, extra = '' }: { who: Person; extra?: string }) {
  const src = who.custom || who.portrait
  return (
    <div className={'portrait ' + extra}>
      {src ? <img alt="" draggable={false} src={src} /> : <b>{who.name[0] || '人'}</b>}
    </div>
  )
}

export function Panel({
  title,
  children,
  wide = false,
  saving = false,
  onClose,
}: {
  title: string
  children: ReactNode
  wide?: boolean
  saving?: boolean
  onClose?: () => void
}) {
  const { close } = useStudio()
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const el = ref.current!
    el.showModal()
    return () => el.close()
  }, [])
  return (
    <dialog
      ref={ref}
      className={wide ? 'wide' : ''}
      onCancel={(e) => {
        e.preventDefault()
        if (!saving) (onClose || close)()
      }}
      onPointerDown={(e) => {
        if (!saving && e.target === ref.current) {
          const rect = ref.current.getBoundingClientRect()
          if (
            e.clientX < rect.left ||
            e.clientX > rect.right ||
            e.clientY < rect.top ||
            e.clientY > rect.bottom
          )
            (onClose || close)()
        }
      }}
    >
      <div className="dialogHead row">
        <h2>{title}</h2>
        <span className="grow" />
        {saving && <small role="status">正在写入…</small>}
        <Icon title="关闭" disabled={saving} onClick={onClose || close}>
          <X />
        </Icon>
      </div>
      <div className="panelBody" inert={saving}>
        {children}
      </div>
      <div className="panelNotice" role="status" />
    </dialog>
  )
}

export function Field({
  name,
  value,
  change,
  textareaRef,
  rows = 0,
  placeholder = '',
  max,
  autoFocus = false,
  note,
  frameless = false,
}: {
  name: string
  value: string
  change: (v: string) => void
  textareaRef?: Ref<HTMLTextAreaElement>
  rows?: number
  placeholder?: string
  max?: number
  autoFocus?: boolean
  note?: string
  frameless?: boolean
}) {
  const props = { autoFocus, value, placeholder, maxLength: max, 'aria-label': name, spellCheck: false }
  return (
    <label className={'field' + (frameless ? ' frameless' : '')}>
      <span className="fieldHead">
        <span className="fieldTitle">
          {frameless && (
            <i className="diamond" aria-hidden="true">
              ◆
            </i>
          )}
          {name}
        </span>
        {note && <small className="fieldNote">{note}</small>}
      </span>
      {frameless && <div className="rule" />}
      {rows ? (
        <span className="textBox">
          <textarea {...props} ref={textareaRef} rows={rows} onChange={(e) => change(e.target.value)} />
        </span>
      ) : (
        <input {...props} onChange={(e) => change(e.target.value)} />
      )}
    </label>
  )
}

export function Tabs({
  items,
  value,
  choose,
}: {
  items: readonly string[]
  value: string
  choose: (t: string) => void
}) {
  return (
    <div className="tabs">
      {items.map((t) => (
        <button key={t} type="button" className={t === value ? 'active' : ''} onClick={() => choose(t)}>
          {t}
        </button>
      ))}
    </div>
  )
}

export function PersonSelect() {
  const { desk, c, focus, page } = useStudio()
  return (
    <select
      aria-label="当前人物"
      value={c.id}
      onChange={(e) =>
        focus(
          desk.people.find((p) => p.id === e.target.value)!,
          page,
        )
      }
    >
      {desk.people
        .filter((p) => !p.archived)
        .map((p) => (
          <option key={p.id} value={p.id}>
            {p.name || '未题名'}
          </option>
        ))}
    </select>
  )
}

export function Header({ title, sub, children }: { title: string; sub?: string; children?: ReactNode }) {
  return (
    <div className="sectionHead row">
      <div className="sectionTitleBlock">
        <h1>{title}</h1>
        {sub && <p className="sectionSub">{sub}</p>}
      </div>
      <div className="grow" />
      <div className="row sectionTools">{children}</div>
    </div>
  )
}

export const displayDate = (at: number) =>
  new Date(at).toLocaleString('zh-CN', { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })
