import { useCallback, useEffect, useRef, useState } from 'react'
import { createRoot } from 'react-dom/client'
import { call, failText, loadDesk, saveDesk } from './bridge'
import { block, person, type Book, type Desk, type Models, type NPC, type Person } from './data'
import { type Popup, type Page, Studio, Panel } from './ui'
import { auraVars, characterAura, ScrollFrame } from './aura'
import { Navbar, Scene, Gallery, Details, NewPerson } from './home'
import { Editor, Inspire, Versions, Sessions } from './editor'
import { Prompts, World, Preview } from './writing'
import { ModelSettings } from './models'
import { Bind, copyNPC, FromGame, Game, Templates } from './game'
import '@fontsource-variable/noto-serif-sc/index.css'
import './style.css'

function App({ initial, providers }: { initial: Desk; providers: Models }) {
  const [desk, setDesk] = useState(initial),
    [models, setModels] = useState(providers),
    [page, setPage] = useState<Page>('造境'),
    [popup, open] = useState<Popup>(''),
    [saved, mark] = useState('已自动保存')
  const [refMsg, refer] = useState(''),
    [retry, setRetry] = useState(''),
    [tab, setTab] = useState('基础设定'),
    [quickDraft, setQuickDraft] = useState('')
  const notice = useRef<HTMLDivElement>(null),
    timer = useRef(0)
  const c = desk.people.find((p) => p.id === desk.current)!
  const model = models.profiles.find((p) => p.Id === models.active)!
  const aura = characterAura(c)

  const toast = useCallback(
    (s: string) =>
      requestAnimationFrame(() => {
        const el = document.querySelector<HTMLElement>('dialog[open] .panelNotice') || notice.current!
        clearTimeout(timer.current)
        document.querySelectorAll('.shown').forEach((n) => n.classList.remove('shown'))
        el.textContent = s
        el.classList.add('shown')
        timer.current = window.setTimeout(() => el.classList.remove('shown'), 3800)
      }),
    [],
  )
  const report = useCallback((e: unknown) => toast(failText(e)), [toast])

  useEffect(() => {
    if (!models.waitDeferred) return
    let cancelled = false
    let check: number
    async function resume() {
      try {
        const next = await call<Models | null>('retryWait')
        if (cancelled) return
        if (!next) {
          check = window.setTimeout(resume, 4000)
          return
        }
        setModels(next)
        if (next.waitNote) toast(next.waitNote)
      } catch (error) {
        if (!cancelled) report(error)
      }
    }
    void resume()
    return () => {
      cancelled = true
      window.clearTimeout(check)
    }
  }, [models, report, toast])

  useEffect(() => {
    let current = true
    mark('保存中…')
    saveDesk(desk)
      .then(() => {
        if (current) mark('已自动保存')
      })
      .catch((e) => {
        mark('保存失败')
        report(e)
      })
    return () => {
      current = false
    }
  }, [desk, report])

  useEffect(() => {
    const key = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && !popup) setPage('造境')
    }
    window.addEventListener('keydown', key)
    return () => window.removeEventListener('keydown', key)
  }, [popup])

  function close() {
    open('')
  }
  function change(part: Partial<Desk>) {
    setDesk((d) => ({ ...d, ...part }))
  }
  function update(part: Partial<Person> | ((p: Person) => Partial<Person>)) {
    setDesk((d) => ({
      ...d,
      people: d.people.map((p) =>
        p.id === c.id ? { ...p, ...(typeof part === 'function' ? part(p) : part) } : p,
      ),
    }))
  }
  function go(p: Page) {
    close()
    setPage(p)
    setTab('基础设定')
    setRetry('')
  }
  function focus(p: Person, dest: Page = '造境') {
    change({ current: p.id })
    go(dest)
  }
  function create(p: Person) {
    setDesk((d) => ({ ...d, people: [p, ...d.people], current: p.id }))
    go('editor')
  }
  function select(id: string) {
    call<Models>('select', { id })
      .then((next) => {
        setModels(next)
        if (next.waitNote) toast(next.waitNote)
      })
      .catch(report)
  }
  function revise(id = '') {
    refer(id)
    open('灵感改写')
  }
  async function importCard() {
    try {
      const data = await call<null | {
        name: string
        title: string
        quote: string
        background: string
        style: string
        greeting: string
        scenario: string
        example: string
        art: string
        book: Book
        system: string
        notes: string
      }>('open', { kind: 'card' })
      if (!data) return
      const { book, art, system, notes, ...content } = data
      const p = person({ ...content, origin: '导入角色卡', book: book.Entries, custom: art || undefined })
      if (system) p.blocks.unshift({ ...block('角色卡系统提示', system), on: false })
      if (notes) p.blocks.push({ ...block('角色卡后置要求', notes), on: false })
      create(p)
      setTimeout(
        () =>
          toast(
            [
              '已导入 ' + p.name,
              ...(notes || system ? ['卡内提示默认停用，可在提示词中开启'] : []),
              ...(book.Notices.length ? [book.Notices.length + ' 条世界书规则需要核对'] : []),
            ].join(' · '),
          ),
        60,
      )
    } catch (e) {
      report(e)
    }
  }
  async function fromNpc(n: NPC, lang?: string) {
    try {
      create(await copyNPC(n, lang))
    } catch (e) {
      report(e)
    }
  }

  const inner = page === 'editor' || page === '试聊'
  return (
    <Studio.Provider
      value={{
        desk,
        c,
        update,
        change,
        models,
        model,
        setModels,
        select,
        go,
        focus,
        create,
        page,
        popup,
        open,
        close,
        toast,
        report,
        saved,
        tab,
        setTab,
        importCard,
        refMsg,
        revise,
        retry,
        setRetry,
        fromNpc,
        quickDraft,
        setQuickDraft,
      }}
    >
      <div
        className={'studio' + (desk.still ? ' still' : '') + (page === '造境' ? ' front' : '')}
        style={{ fontSize: desk.scale + '%', ...auraVars(aura) }}
      >
        <ScrollFrame />
        {!inner && <Navbar />}
        {inner ? (
          <Editor />
        ) : page === '造境' ? (
          <Scene />
        ) : page === '人物志' ? (
          <Gallery />
        ) : page === '世界书' ? (
          <World key={c.id} />
        ) : page === '提示词' ? (
          <Prompts key={c.id} />
        ) : page === '模型' ? (
          <ModelSettings />
        ) : (
          <Game />
        )}
        {popup === '新建角色' ? (
          <NewPerson />
        ) : popup === '版本' ? (
          <Versions />
        ) : popup === '会话记录' ? (
          <Sessions />
        ) : popup === '灵感改写' ? (
          <Inspire />
        ) : popup === '模型方案' ? (
          <ModelSettings dialog />
        ) : popup === '上下文' ? (
          <Panel title="试聊上下文预览" wide>
            <Preview />
          </Panel>
        ) : popup === '绑定' ? (
          <Bind />
        ) : popup === '游戏人物' ? (
          <FromGame />
        ) : popup === '游戏模板' ? (
          <Templates />
        ) : popup ? (
          <Details />
        ) : null}
        <div className="notice" ref={notice} role="status" />
      </div>
    </Studio.Provider>
  )
}

const root = createRoot(document.getElementById('root')!)
Promise.all([loadDesk(), call<Models>('profiles')])
  .then(([initial, providers]) => root.render(<App initial={initial} providers={providers} />))
  .catch((e) => root.render(<p className="error">人物库未能打开。{failText(e)}</p>))
