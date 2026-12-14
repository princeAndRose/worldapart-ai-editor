import { useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { ArrowDown, ArrowUp, Check, Download, Eye, Plus, Trash2, Upload } from 'lucide-react'
import {
  blankLore,
  block,
  context,
  expandBlock,
  tokens,
  message,
  snapshot,
  type Book,
  type Lore,
  type Block,
} from './data'
import { call } from './bridge'
import { Field, Header, Icon, PersonSelect, useStudio } from './ui'

const BLOCK_COLORS = ['#4D8F81', '#B83A2A', '#C8AA70', '#5B84A6', '#8A6A94', '#787E78', '#A66F4C']

const VAR_META: { key: string; label: string }[] = [
  { key: 'char', label: '角色名' },
  { key: 'user', label: '我的称呼' },
  { key: 'title', label: '角色身份' },
  { key: 'background', label: '人物背景' },
  { key: 'style', label: '说话方式' },
  { key: 'scenario', label: '相遇与关系' },
  { key: 'world', label: '世界书' },
  { key: 'memory', label: '私人记忆' },
  { key: 'example', label: '对话示例' },
  { key: 'greeting', label: '开场白' },
  { key: 'quote', label: '题词' },
]

function highlightMatches(text: string, entries: Lore[]): ReactNode {
  if (!text) return <span className="muted">输入一句你想测试的对话，命中的关键词会实时标红…</span>
  // Use the same tokenization and case rules as the chat context, including secondary keys.
  const hits: [number, number][] = []
  for (const entry of entries) {
    if (entry.Always) continue
    const sample = entry.CaseSensitive ? text : text.toLowerCase()
    for (const raw of [...tokens(entry.Keywords), ...tokens(entry.Secondary)]) {
      const word = entry.CaseSensitive ? raw : raw.toLowerCase()
      for (let i = sample.indexOf(word); i >= 0; i = sample.indexOf(word, i + word.length)) {
        hits.push([i, i + word.length])
      }
    }
  }
  hits.sort((a, b) => a[0] - b[0] || b[1] - a[1])
  const parts: ReactNode[] = []
  let cursor = 0
  for (const [start, end] of hits) {
    if (start < cursor) continue
    parts.push(text.slice(cursor, start), <mark key={start}>{text.slice(start, end)}</mark>)
    cursor = end
  }
  return [...parts, text.slice(cursor)]
}

export function World({ compact = false }: { compact?: boolean }) {
  const { c, desk, update, toast, report } = useStudio()
  const [id, pick] = useState(''),
    [test, tryText] = useState(''),
    [notices, note] = useState<string[]>([])
  const row = c.book.find((e) => e.Id === id) || c.book[0]
  const ctx = simulatedContext(c, desk.user || '我', test)
  const updateRow = (change: Partial<Lore>) =>
    update({ book: c.book.map((e) => (e === row ? { ...row, ...change } : e)) })

  async function read() {
    try {
      const book = await call<Book | null>('open', { kind: 'book' })
      if (book) {
        if (!book.Entries.length) return toast('这本世界书没有可导入的条目')
        update({ book: [...c.book, ...book.Entries], versions: snapshot(c, '导入世界书前') })
        pick(book.Entries[0].Id)
        note(book.Notices)
        toast('已导入 ' + book.Entries.length + ' 条设定')
      }
    } catch (e) {
      report(e)
    }
  }

  async function save() {
    try {
      if (await call('export', { kind: 'book', name: c.name + ' · 世界书', entries: c.book }))
        toast('世界书已导出')
    } catch (e) {
      report(e)
    }
  }

  const tools = (
    <>
      <button className="outline" onClick={read}>
        <Upload />
        导入
      </button>
      <button className="outline" disabled={!c.book.length} onClick={save}>
        <Download />
        导出
      </button>
      <button
        className="primary"
        onClick={() => {
          const e = blankLore()
          update({ book: [e, ...c.book] })
          pick(e.Id)
        }}
      >
        <Plus />
        新增条目
      </button>
    </>
  )

  const list = (
    <>
      {c.book.map((e) => (
        <button key={e.Id} className={'listRow' + (row === e ? ' active' : '')} onClick={() => pick(e.Id)}>
          {ctx.entries.includes(e) && <Check style={{ color: 'var(--jade-hi)' }} />}
          <span>{e.Name || '未题名'}</span>
          <small>{e.Enabled ? (e.Always ? '始终生效' : e.Keywords || '未设触发词') : '已停用'}</small>
        </button>
      ))}
    </>
  )

  const editor = row ? (
    <div>
      <div className="row">
        <label className="check">
          <input
            type="checkbox"
            checked={row.Enabled}
            onChange={() => updateRow({ Enabled: !row.Enabled })}
          />
          启用
        </label>
        <label className="check">
          <input type="checkbox" checked={row.Always} onChange={() => updateRow({ Always: !row.Always })} />
          始终生效
        </label>
        <span className="grow" />
        <Icon
          title="删除条目并存档"
          onClick={() => {
            update({ book: c.book.filter((e) => e !== row), versions: snapshot(c, '删除条目前') })
            toast('已删除，可从版本恢复')
          }}
        >
          <Trash2 />
        </Icon>
      </div>
      <Field name="条目名称" value={row.Name} change={(Name) => updateRow({ Name })} max={80} />
      {!row.Always && (
        <Field
          name="触发关键词"
          value={row.Keywords}
          change={(Keywords) => updateRow({ Keywords })}
          placeholder="用逗号隔开，例如 河望镇，客栈"
          max={2000}
        />
      )}
      <Field
        name="背景内容"
        rows={4}
        value={row.Content}
        change={(Content) => updateRow({ Content })}
        max={12000}
      />
      <details>
        <summary>更多触发条件与顺序</summary>
        <div className="row wrap">
          <label className="check">
            <input
              type="checkbox"
              checked={row.MatchAll}
              onChange={() => updateRow({ MatchAll: !row.MatchAll })}
            />
            需要同时命中全部关键词
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={row.CaseSensitive}
              onChange={() => updateRow({ CaseSensitive: !row.CaseSensitive })}
            />
            区分大小写
          </label>
        </div>
        <Field name="附加关键词" value={row.Secondary} change={(Secondary) => updateRow({ Secondary })} />
        <div className="row wrap">
          <select
            aria-label="次要条件"
            value={row.Logic}
            onChange={(e) => updateRow({ Logic: +e.target.value })}
          >
            {['任一命中', '未全部命中', '全部未命中', '全部命中'].map((s, i) => (
              <option key={s} value={i}>
                {s}
              </option>
            ))}
          </select>
          <select
            aria-label="检索范围"
            value={row.Scope}
            onChange={(e) => updateRow({ Scope: e.target.value })}
          >
            <option value="last-user">检查最近一句</option>
            <option value="recent-users">检查最近五句</option>
          </select>
        </div>
        <Field
          name="系统提示需包含"
          value={row.SystemMatch}
          change={(SystemMatch) => updateRow({ SystemMatch })}
        />
        <Field
          name="优先级（数字越大越靠前）"
          value={String(row.Priority)}
          change={(v) => updateRow({ Priority: Number(v) || 0 })}
        />
      </details>

      <div className="wbTestBox">
        <div className="row" style={{ marginBottom: 8 }}>
          <span className="fieldTitle">
            <i className="diamond">◆</i>测试触发效果
          </span>
          <span className="grow" />
          <small style={{ color: 'var(--gold)' }}>
            {ctx.entries.length ? `已触发 ${ctx.entries.length} 条` : '尚未触发条目'}
          </small>
        </div>
        <input
          aria-label="试触发"
          placeholder="输入一句你想测试的对话，看看哪些条目会被触发…"
          value={test}
          onChange={(e) => tryText(e.target.value)}
        />
        {test && <div className="wbHighlight">{highlightMatches(test, ctx.entries)}</div>}
        {ctx.entries.length > 0 && !ctx.worldIncluded && <WorldNotice />}
        {!!ctx.entries.length && (
          <div className="wbHitList">
            {ctx.entries.map((e, i) => (
              <div key={e.Id} className="wbHitCard">
                <div className="row" style={{ marginBottom: 3 }}>
                  <small style={{ color: 'var(--gold)' }}>第 {i + 1} 条</small>
                  <strong>{e.Name || '未题名'}</strong>
                  <small>{e.Always ? '始终生效' : e.Keywords}</small>
                </div>
                <small>
                  {e.Content.slice(0, 120)}
                  {e.Content.length > 120 ? '…' : ''}
                </small>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  ) : (
    <p className="emptyNote">还没有世界书条目。点右上角「新增条目」给{c.name}添一段背景故事吧。</p>
  )

  const alerts = notices.length ? (
    <details>
      <summary>{notices.length} 条导入说明</summary>
      {notices.map((s, i) => (
        <p key={i}>{s}</p>
      ))}
    </details>
  ) : null

  if (compact)
    return (
      <div className="compact">
        <div className="row wrap">{tools}</div>
        {alerts}
        {row && (
          <select
            aria-label="世界书条目"
            className="full"
            value={row.Id}
            onChange={(e) => pick(e.target.value)}
          >
            {c.book.map((e) => (
              <option key={e.Id} value={e.Id}>
                {e.Name}
              </option>
            ))}
          </select>
        )}
        {editor}
      </div>
    )

  return (
    <main className="room">
      <Header title="世界书" sub="聊天说到关键词时，自动把对应的背景故事提醒给角色">
        <PersonSelect />
        {tools}
      </Header>
      <div className="split">
        <div className="list scroll">{list}</div>
        <section className="paper scroll">
          {alerts}
          {editor}
        </section>
      </div>
    </main>
  )
}

function simulatedContext(c: Parameters<typeof context>[0], user: string, text: string) {
  const next = text.trim()
  return context(c, user, next ? [...c.chat, message('user', next)] : c.chat)
}

function WorldNotice() {
  return <p className="muted">条目已命中。要让试聊用到它，请在已启用的提示块中插入「世界书」。</p>
}

function usePreview() {
  const { c, desk } = useStudio()
  const [input, change] = useState('')
  const user = desk.user || '我'
  const ctx = simulatedContext(c, user, input)
  return { ctx, input, change, user }
}
export function Preview() {
  return <PreviewContent preview={usePreview()} />
}
function PreviewContent({
  preview,
  activeBlockId,
}: {
  preview: ReturnType<typeof usePreview>
  activeBlockId?: string
}) {
  const { c, models } = useStudio()
  const { ctx, input, change, user } = preview
  return (
    <>
      <Field name="模拟下一句话" value={input} change={change} placeholder="留空查看当前试聊上下文" />
      <small>
        系统提示 {ctx.system.length} 字　·　命中世界书：{ctx.entries.map((e) => e.Name).join('、') || '无'}
      </small>
      <div style={{ marginTop: 10 }}>
        {ctx.entries.length > 0 && !ctx.worldIncluded && <WorldNotice />}
        {models.plugins?.some((p) => p.Enabled && p.Hooks.includes('before-send')) && (
          <p className="muted">下方是发送前的内容，启用的插件可能在发送时追加提示。</p>
        )}
        {c.blocks.map((b, i) => {
          const text = ctx.segments[i]
          if (!text) return null
          const color = BLOCK_COLORS[i % BLOCK_COLORS.length]
          return (
            <div
              key={b.id}
              className={'previewSeg' + (activeBlockId === b.id ? ' lit' : '')}
              style={{ borderLeftColor: color }}
            >
              <div style={{ fontSize: '0.78rem', color, marginBottom: 4 }}>{b.name}</div>
              <pre style={{ margin: 0, padding: 0, background: 'none', border: 0 }}>{text}</pre>
            </div>
          )
        })}
        {ctx.messages
          .filter((m) => m.role !== 'system')
          .map((m, i) => (
            <div key={i} className="previewSeg">
              <h4>{{ system: '系统', user, assistant: c.name }[m.role]}</h4>
              <pre style={{ margin: 0, padding: 0, background: 'none', border: 0 }}>{m.content}</pre>
            </div>
          ))}
      </div>
    </>
  )
}

export function Prompts() {
  const { c, update, open, toast } = useStudio()
  const [id, pick] = useState('')
  const [hovered, setHovered] = useState('')
  const [tipVar, setTipVar] = useState('')
  const preview = usePreview()
  const { ctx, user } = preview
  const b = c.blocks.find((v) => v.id === id) || c.blocks[0]
  const index = c.blocks.indexOf(b)
  const bodyInput = useRef<HTMLTextAreaElement>(null)
  useLayoutEffect(() => {
    const el = bodyInput.current
    if (el) el.setSelectionRange(el.value.length, el.value.length)
  }, [b.id])

  const blockStats = c.blocks.map((v, i) => ({
    block: v,
    color: BLOCK_COLORS[i % BLOCK_COLORS.length],
    len: ctx.segments[i].length,
  }))
  const totalChars = blockStats.reduce((sum, x) => sum + x.len, 0)

  const set = (patch: Partial<Block>) =>
    update({ blocks: c.blocks.map((v) => (v === b ? { ...v, ...patch } : v)) })

  function move(n: number) {
    const items = [...c.blocks]
    items.splice(index, 1)
    items.splice(n, 0, b)
    pick(b.id)
    update({ blocks: items })
  }

  function insertVariable(key: string) {
    const el = bodyInput.current
    if (!el) return
    el.setRangeText('{{' + key + '}}', el.selectionStart, el.selectionEnd, 'end')
    set({ body: el.value })
    el.focus()
  }

  const previewVal = (k: string) => expandBlock(`{{${k}}}`, c, user, ctx.world) || '（当前为空）'

  return (
    <main className="room">
      <Header title="提示词" sub="决定发给 AI 的内容顺序与开关，悬停左侧可对照右侧完整效果">
        <PersonSelect />
        <button className="outline" onClick={() => open('游戏模板')}>
          游戏全局模板
        </button>
        <button
          className="primary"
          onClick={() => {
            const item = block('新提示块', '')
            update({ blocks: [...c.blocks, item] })
            pick(item.id)
          }}
        >
          <Plus />
          添加提示块
        </button>
      </Header>

      <div className="ctxRibbonWrap">
        <div className="ctxBar">
          {blockStats
            .filter((x) => x.len > 0)
            .map((x) => (
              <div
                key={x.block.id}
                title={`${x.block.name} · 约 ${x.len} 字`}
                style={{
                  width: `${(x.len / Math.max(1, totalChars)) * 100}%`,
                  background: x.color,
                  opacity: hovered && hovered !== x.block.id ? 0.3 : 0.92,
                  transition: 'all 0.2s',
                }}
              />
            ))}
        </div>
        <div className="ctxLegend">
          {blockStats
            .filter((x) => x.len > 0)
            .map((x) => (
              <span key={x.block.id} className="ctxLegendItem">
                <span className="ctxDot" style={{ background: x.color }} />
                {x.block.name} {Math.round((x.len / Math.max(1, totalChars)) * 100)}%
              </span>
            ))}
          <span className="grow" />
          <span style={{ color: 'var(--gold)' }}>系统提示 {ctx.system.length} 字</span>
        </div>
      </div>

      <div className="split thirds">
        <div className="list scroll">
          {c.blocks.map((v, i) => (
            <button
              className={'listRow' + (b.id === v.id ? ' active' : '')}
              key={v.id}
              onClick={() => pick(v.id)}
              onMouseEnter={() => setHovered(v.id)}
              onMouseLeave={() => setHovered('')}
              style={{
                borderLeft: `3px solid ${BLOCK_COLORS[i % BLOCK_COLORS.length]}`,
                opacity: v.on ? 1 : 0.48,
              }}
            >
              <span>
                {i + 1}　{v.name || '未题名'}
              </span>
              <small>
                {!v.on ? '已停用' : blockStats[i].len ? `约 ${blockStats[i].len} 字` : '当前为空'}
              </small>
            </button>
          ))}
        </div>

        <section className="paper scroll">
          <div className="row">
            <label className="check">
              <input type="checkbox" checked={b.on} onChange={() => set({ on: !b.on })} />
              试聊启用
            </label>
            <div className="grow" />
            <Icon title="上移" disabled={!index} onClick={() => move(index - 1)}>
              <ArrowUp />
            </Icon>
            <Icon title="下移" disabled={index === c.blocks.length - 1} onClick={() => move(index + 1)}>
              <ArrowDown />
            </Icon>
            <Icon
              title="删除提示块并存档"
              disabled={c.blocks.length === 1}
              onClick={() => {
                update({ blocks: c.blocks.filter((v) => v !== b), versions: snapshot(c, '删除提示块前') })
                toast('可从版本恢复')
              }}
            >
              <Trash2 />
            </Icon>
          </div>
          <Field name="模块名称" value={b.name} change={(name) => set({ name })} />
          <Field
            name="提示词内容"
            textareaRef={bodyInput}
            rows={8}
            value={b.body}
            change={(body) => set({ body })}
          />
          <small>点击标签在光标处插入变量，悬停可预览内容。</small>
          <div className="tokens">
            {VAR_META.map(({ key, label }) => (
              <button
                key={key}
                title={`插入 {{${key}}}`}
                onMouseEnter={() => setTipVar(key)}
                onMouseLeave={() => setTipVar('')}
                onClick={() => insertVariable(key)}
              >
                + {label}
              </button>
            ))}
          </div>
          {tipVar && (
            <div className="varTipBox">
              <strong style={{ color: 'var(--jade-hi)' }}>
                「{VAR_META.find((v) => v.key === tipVar)?.label}」当前实际内容：
              </strong>
              <div>{previewVal(tipVar).slice(0, 220)}</div>
            </div>
          )}
        </section>

        <section className="paper scroll">
          <h2 className="row" style={{ marginBottom: 12 }}>
            <Eye />
            试聊上下文预览
          </h2>
          <PreviewContent preview={preview} activeBlockId={hovered || b.id} />
        </section>
      </div>
    </main>
  )
}
