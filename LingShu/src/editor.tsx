import { speak, ToolEdit } from './tools'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import {
  ArrowLeft,
  Check,
  Volume2,
  ChevronLeft,
  ChevronRight,
  Clock3,
  Columns2,
  Eye,
  FolderClock,
  ImagePlus,
  LoaderCircle,
  MessageSquarePlus,
  PenLine,
  RefreshCw,
  RotateCcw,
  SendHorizontal,
  Sparkles,
  Square,
  Star,
} from 'lucide-react'
import { call, failText } from './bridge'
import {
  context,
  expand,
  labels,
  message,
  parseProposal,
  person,
  photo,
  artType,
  propose,
  snapshot,
  uid,
  type Key,
  type Msg,
  type Person,
  type Tone,
} from './data'
import { MoonGate } from './aura'
import { displayDate, Field, Icon, Panel, Portrait, Rule, Tabs, useStudio } from './ui'
import { World } from './writing'
import { GameFields } from './game'

const TRAIT_POOL = [
  '外柔内刚',
  '话里有话',
  '点到为止',
  '爱用烟火打比方',
  '藏着旧事',
  '不轻易示弱',
  '清冷自持',
  '直来直去',
  '护短热心',
  '老成持重',
]

function formatReply(text: string): ReactNode {
  const parts = text.split(/(（[^（）\n]{2,160}）|\([^()\n]{2,160}\))/g)
  if (parts.length === 1) return text
  return parts.map((seg, i) =>
    (seg.startsWith('（') && seg.endsWith('）')) || (seg.startsWith('(') && seg.endsWith(')')) ? (
      <span key={i} className="beat">
        {seg}
      </span>
    ) : (
      <span key={i}>{seg}</span>
    ),
  )
}

// Only replace a line created by the compass. Leave hand-written descriptions intact.
function initialTone(c: Person): Tone {
  const first = c.style.split('\n', 1)[0]
  if (c.tone && c.tone.line === first) return c.tone
  // Earlier builds only kept the text, so recover the nearest positions from its exact format.
  const previous =
    /^语气倾向：(温和亲近|克制疏离|不远不近、自有分寸)，(含蓄留白、情绪藏在细节里|直率坦荡、有话直说|收放自然)，用词(贴近市井烟火|偏烟火古韵|清雅出尘)(?:；性格特点：(.+))?。$/.exec(
      first,
    )
  if (previous) {
    const [, close, direct, word, traits] = previous
    return {
      x: close === '温和亲近' ? 78 : close === '克制疏离' ? 22 : 50,
      y: direct === '收放自然' ? 50 : direct.startsWith('含蓄') ? 78 : 22,
      eth: word === '清雅出尘' ? 80 : word === '贴近市井烟火' ? 20 : 45,
      traits: traits?.split('、') ?? [],
      line: first,
    }
  }
  return { x: 50, y: 50, eth: 40, traits: [], line: '' }
}
function ToneCompass() {
  const { c, update, setTab, toast } = useStudio()
  const svgRef = useRef<SVGSVGElement>(null)
  const dragging = useRef(false)
  const initial = initialTone(c)
  const [pos, setPos] = useState({ x: initial.x, y: initial.y })
  const [eth, setEth] = useState(initial.eth)
  const [traits, setTraits] = useState(initial.traits)

  function updateFromPointer(clientX: number, clientY: number) {
    const svg = svgRef.current
    if (!svg) return
    const r = svg.getBoundingClientRect()
    let dx = ((clientX - r.left) / r.width) * 244 - 122
    let dy = ((clientY - r.top) / r.height) * 244 - 122
    const d = Math.hypot(dx, dy)
    if (d > 86) {
      dx = (dx / d) * 86
      dy = (dy / d) * 86
    }
    setPos({
      x: Math.max(0, Math.min(100, 50 + (dx / 86) * 50)),
      y: Math.max(0, Math.min(100, 50 - (dy / 86) * 50)),
    })
  }

  const sx = 122 + ((pos.x - 50) / 50) * 86
  const sy = 122 - ((pos.y - 50) / 50) * 86
  const ethText = eth < 32 ? '贴近市井烟火' : eth < 66 ? '偏烟火古韵' : '清雅出尘'

  const sample =
    Math.abs(pos.x - 50) < 13 && Math.abs(pos.y - 50) < 13
      ? eth >= 66
        ? '「山水有相逢，愿你此去一路平安。」'
        : '「明日便走了？路上照顾好自己，到了捎个信。」'
      : pos.x >= 55 && pos.y >= 55
        ? eth >= 66
          ? '「山风凛冽，且披上这件大氅。红尘路远，我只在松下温茶候你归讯。」'
          : '「江风冷，衣襟扣严些。我这儿不送远客，只在廊下多留一盏灯。」'
        : pos.x >= 55 && pos.y < 55
          ? eth >= 66
            ? '「你既决意北行，我便陪你同赴这一程——前路再险，也总好过独行！」'
            : '「明日便走？那我今夜就替你备些干粮，省得你在外头吃苦还不肯写信！」'
          : pos.x < 55 && pos.y >= 55
            ? eth >= 66
              ? '「缘聚缘散，本是常理。道友珍重，山门之外各自保重。」'
              : '「客官慢走，外头露重。渡口每日卯时开船，莫误了时辰。」'
            : eth >= 66
              ? '「此去北境凶险非常，若无十足把握，我劝你此刻便回头。」'
              : '「走就走吧，何必特意跑来告诉我？账结清了，各自安好便是。」'

  function toggleTrait(t: string) {
    setTraits((arr) => (arr.includes(t) ? arr.filter((v) => v !== t) : [...arr, t]))
  }

  function applyTone() {
    const closeness = pos.x > 65 ? '温和亲近' : pos.x < 38 ? '克制疏离' : '不远不近、自有分寸'
    const subtlety = pos.y > 62 ? '含蓄留白、情绪藏在细节里' : pos.y < 38 ? '直率坦荡、有话直说' : '收放自然'
    const line = `语气倾向：${closeness}，${subtlety}，用词${ethText}${traits.length ? '；性格特点：' + traits.join('、') : ''}。`
    const rest = initial.line ? c.style.slice(initial.line.length).replace(/^\n/, '') : c.style
    update({
      tone: { ...pos, eth, traits, line },
      style: [line, rest].filter(Boolean).join('\n'),
      versions: snapshot(c, '性格微调前'),
    })
    setTab('基础设定')
    toast('已写入性格与说话方式（原稿已自动留档）')
  }

  return (
    <div className="compassWrap">
      <div className="compassCard">
        <div className="compassCol">
          <svg
            ref={svgRef}
            className="compassSvg"
            viewBox="0 0 244 244"
            onPointerDown={(e) => {
              dragging.current = true
              e.currentTarget.setPointerCapture(e.pointerId)
              updateFromPointer(e.clientX, e.clientY)
            }}
            onPointerMove={(e) => {
              if (dragging.current) updateFromPointer(e.clientX, e.clientY)
            }}
            onLostPointerCapture={() => {
              dragging.current = false
            }}
          >
            <circle
              cx="122"
              cy="122"
              r="96"
              fill="#0F0F0D"
              stroke="#C8AA70"
              strokeOpacity="0.38"
              strokeWidth="1"
            />
            <circle
              cx="122"
              cy="122"
              r="88"
              fill="none"
              stroke="#C8AA70"
              strokeOpacity="0.14"
              strokeWidth="0.7"
            />
            <circle
              cx="122"
              cy="122"
              r="64"
              fill="none"
              stroke="#C8AA70"
              strokeOpacity="0.2"
              strokeWidth="0.9"
              strokeDasharray="3 4"
            />
            <circle
              cx="122"
              cy="122"
              r="32"
              fill="none"
              stroke="#C8AA70"
              strokeOpacity="0.16"
              strokeWidth="0.8"
            />
            <line
              x1="26"
              y1="122"
              x2="218"
              y2="122"
              stroke="#C8AA70"
              strokeOpacity="0.24"
              strokeWidth="0.9"
            />
            <line
              x1="122"
              y1="26"
              x2="122"
              y2="218"
              stroke="#C8AA70"
              strokeOpacity="0.24"
              strokeWidth="0.9"
            />
            <line x1="54" y1="54" x2="190" y2="190" stroke="#C8AA70" strokeOpacity="0.09" strokeWidth="0.8" />
            <line x1="190" y1="54" x2="54" y2="190" stroke="#C8AA70" strokeOpacity="0.09" strokeWidth="0.8" />
            <text x="122" y="16" textAnchor="middle" fontSize="11.5" fill="#C8AA70">
              含蓄内敛
            </text>
            <text x="122" y="236" textAnchor="middle" fontSize="11.5" fill="#C8AA70">
              直率坦荡
            </text>
            <text x="8" y="126" textAnchor="start" fontSize="11.5" fill="#A89E8E">
              疏
            </text>
            <text x="236" y="126" textAnchor="end" fontSize="11.5" fill="#A89E8E">
              亲
            </text>
            <line
              x1="122"
              y1="122"
              x2={sx}
              y2={sy}
              stroke="#C8AA70"
              strokeWidth="1.25"
              strokeOpacity="0.62"
            />
            <g transform={`translate(${sx}, ${sy})`}>
              <circle r="15" fill="rgba(184, 58, 42, 0.24)" />
              <circle r="7.5" fill="#C64130" stroke="#EBD3A5" strokeWidth="1.8" />
            </g>
          </svg>
          <small>
            拖动红点微调 · 亲近 {Math.round(pos.x)} · 含蓄 {Math.round(pos.y)}
          </small>
        </div>

        <div className="compassRight">
          <div>
            <small>语气示例随红点和滑杆变化。写入后可在试聊中体验。</small>
            <div className="compassSample">{sample}</div>
          </div>
          <div>
            <div className="row">
              <small>烟火气</small>
              <span className="grow" />
              <small style={{ color: 'var(--gold)' }}>{ethText}</small>
              <span className="grow" />
              <small>出尘仙气</small>
            </div>
            <input
              aria-label="烟火气与仙气"
              type="range"
              min={0}
              max={100}
              value={eth}
              className="goldRange"
              onChange={(e) => setEth(+e.target.value)}
            />
          </div>
          <button type="button" className="primary full" onClick={applyTone}>
            把这份语气写入性格设定
          </button>
        </div>
      </div>

      <div>
        <div className="fieldHead">
          <span className="fieldTitle">
            <i className="diamond">◆</i>性格标签
          </span>
          <small>点选即可增删，不用自己硬写大段设定</small>
        </div>
        <div className="traitGrid">
          {TRAIT_POOL.map((t) => {
            const on = traits.includes(t)
            return (
              <button
                key={t}
                type="button"
                aria-pressed={on}
                className={'traitPill' + (on ? ' on' : '')}
                onClick={() => toggleTrait(t)}
              >
                {on ? '✓ ' : '+ '}
                {t}
              </button>
            )
          })}
        </div>
      </div>
    </div>
  )
}

export function Editor() {
  const { c, go, page, tab, setTab, open, saved, revise, update, quickDraft } = useStudio()
  const solo = page === '试聊'
  const [focusMode, setFocusMode] = useState(false)
  const [phone, switchPhone] = useState(() => !!quickDraft)

  const fields: Key[] =
    tab === '基础设定' ? ['background', 'style', 'greeting'] : ['scenario', 'example', 'memory']

  return (
    <div
      className={
        'editor' +
        (solo ? ' alone' : '') +
        (!solo && focusMode ? ' focusMode' : '') +
        (phone ? ' mobileChat' : '')
      }
    >
      <header className="row">
        <button className="back" onClick={() => go('造境')}>
          <ArrowLeft />
          返回首页
        </button>

        <div className="editorTopCenter">
          <div className="triGroup">
            <button
              className={solo ? 'active' : ''}
              onClick={() => {
                setFocusMode(false)
                switchPhone(false)
                go('试聊')
              }}
            >
              纯试聊
            </button>
            <button
              className={!solo && !focusMode ? 'active' : ''}
              onClick={() => {
                setFocusMode(false)
                switchPhone(false)
                if (solo) go('editor')
              }}
            >
              边改边聊
            </button>
            <button
              className={!solo && focusMode ? 'active' : ''}
              onClick={() => {
                if (solo) go('editor')
                switchPhone(false)
                setFocusMode(true)
              }}
            >
              专注写作
            </button>
          </div>
        </div>

        <div className="row editorTopRight">
          <button className="outline" onClick={() => open('版本')}>
            版本
          </button>
          <button className="outline" onClick={() => open('角色卡')}>
            角色卡
          </button>
          <button className="primary" onClick={() => open('绑定')}>
            应用到游戏
          </button>
        </div>
      </header>

      <div className="workspace">
        <div className="stageColumn">
          <MoonGate className={artType(c) === 'empty' ? 'scenery' : ''} />
          <aside className={'painting ' + artType(c)}>
            {artType(c) !== 'empty' && <img alt={c.name} src={photo(c)} />}
          </aside>
          <div className="paintingTools">
            <button className="paintingName" title="编辑人物基本信息" onClick={() => open('作品信息')}>
              <h1>{c.name || '未题名'}</h1>
              <span>
                {c.title || '填写身份'}
                <PenLine />
              </span>
            </button>
            <Icon className="paintingArtBtn" title="更换立绘" onClick={() => open('立绘')}>
              <ImagePlus />
            </Icon>
          </div>
          <Chat key={c.id} />
        </div>

        {!solo && (
          <section className="write">
            <div className="writeHead">
              <Tabs
                items={[
                  '基础设定',
                  '性格微调',
                  '对话与记忆',
                  '世界书',
                  ...(c.npc != null ? ['游戏字段'] : []),
                ]}
                value={tab}
                choose={setTab}
              />
              <small className={'savedTag row' + (saved === '保存失败' ? ' failed' : '')} role="status">
                {saved === '已自动保存' && <Check />}
                {saved}
              </small>
            </div>

            <div className="writing scroll" key={tab}>
              {tab === '性格微调' ? (
                <ToneCompass key={JSON.stringify([c.id, c.style.split('\n', 1)[0], c.tone])} />
              ) : tab === '世界书' ? (
                <World compact />
              ) : tab === '游戏字段' ? (
                <GameFields />
              ) : (
                fields.map((k, i) => (
                  <Field
                    key={k}
                    frameless
                    name={k === 'style' ? '性格与说话方式' : labels[k]}
                    note={
                      k === 'memory'
                        ? '试聊和 AI 改写会发给所选模型，不随角色卡导出'
                        : c[k]
                          ? `${c[k].length} 字`
                          : undefined
                    }
                    value={c[k]}
                    rows={tab === '基础设定' ? [4, 5, 3][i] : [3, 6, 3][i]}
                    change={(s) =>
                      update(k === 'greeting' ? { greeting: s, pendingOpening: undefined } : { [k]: s })
                    }
                    placeholder={
                      (
                        {
                          background: '写下此人的来历与未了心愿…',
                          style: '说话的节奏，待人的分寸…',
                          greeting: '第一次见面时，会说些什么？',
                          scenario: '你们如何相遇，又是什么关系？',
                          example: '{{user}}：我们见过吗？\n{{char}}：昨夜的梦，也算么？',
                          memory: '记下这位人物与你共同经历的事。',
                        } as Record<string, string>
                      )[k]
                    }
                  />
                ))
              )}
            </div>

            <footer className="row">
              <button className="outline accent" onClick={() => revise()}>
                <Sparkles />让 AI 帮我改写
              </button>
              <span className="grow" />
              <small>下次试聊使用最新设定</small>
              <Icon title="查看试聊上下文" onClick={() => open('上下文')}>
                <Eye />
              </Icon>
            </footer>
          </section>
        )}
      </div>

      {!solo && !focusMode && (
        <button className="phoneToggle outline" onClick={() => switchPhone(!phone)}>
          {phone ? '写设定' : '试聊'}
        </button>
      )}
    </div>
  )
}

export function Chat() {
  const {
    desk,
    c,
    update,
    model,
    models,
    select,
    open,
    report,
    toast,
    revise,
    retry,
    setRetry,
    page,
    quickDraft,
    setQuickDraft,
  } = useStudio()
  const [input, set] = useState(''),
    [busy, start] = useState(''),
    [error, err] = useState('')
  const [edit, editing] = useState(''),
    [text, write] = useState(''),
    [compareId, setCompareId] = useState('')
  const log = useRef<HTMLDivElement>(null),
    job = useRef(''),
    area = useRef<HTMLTextAreaElement>(null)

  useEffect(() => {
    const el = log.current
    if (el) el.scrollTop = el.scrollHeight
  }, [c.chat.length])
  useEffect(() => {
    if (compareId) log.current?.querySelector('.abCompareGrid')?.scrollIntoView({ block: 'nearest' })
  }, [compareId])

  useEffect(
    () => () => {
      if (job.current) void call('cancel', { token: job.current }).catch(() => {})
      job.current = ''
    },
    [],
  )

  useEffect(() => {
    if (retry) {
      const id = retry
      setRetry('')
      void send(id)
    }
  }, [retry])

  useEffect(() => {
    if (quickDraft) {
      const textToSend = quickDraft
      setQuickDraft('')
      void send('', textToSend)
    }
  }, [quickDraft])

  function change(id: string, patch: Partial<Msg>) {
    update((p) => ({ chat: p.chat.map((m) => (m.id === id ? { ...m, ...patch } : m)) }))
  }

  async function send(id = '', directText = '') {
    if (job.current) return
    let turns = c.chat
    const index = id ? turns.findIndex((m) => m.id === id) : -1
    const outbound = (directText || input).trim()
    if (index >= 0) turns = turns.slice(0, index)
    else if (outbound) {
      turns = [...turns, message('user', outbound)]
      if (!directText) set('')
      update({ chat: turns })
    } else if (turns.at(-1)?.role !== 'user') return

    const token = uid()
    job.current = token
    start(token)
    err('')
    try {
      const reply = await call<string>(
        'chat',
        { trial: true, messages: context(c, desk.user || '我', turns).messages },
        token,
      )
      if (job.current !== token) return
      if (desk.voice && desk.auto) speak(desk, c.name, reply).catch(report)
      const source = model.Name + (model.Model ? ' · ' + model.Model : '')
      if (index >= 0) {
        const m = c.chat[index]
        const alternatives = [...(m.alternatives || [m.content]), reply]
        const stars = [...(m.stars || [!!m.star]), false]
        const sources = [...(m.sources || ['']), source]
        change(id, {
          alternatives,
          stars,
          sources,
          index: alternatives.length - 1,
          content: reply,
          star: false,
        })
      } else update((p) => ({ chat: [...p.chat, { ...message('assistant', reply), sources: [source] }] }))
    } catch (e) {
      if (job.current === token) err(failText(e))
    } finally {
      if (job.current === token) {
        job.current = ''
        start('')
        area.current?.focus()
      }
    }
  }

  function collect(m: Msg, i: number) {
    const before = c.chat[i - 1]
    const line =
      (before?.role === 'user' ? '{{user}}：' + before.content + '\n' : '') + '{{char}}：' + m.content
    if (c.example.includes(line)) return toast('这句已在对话示例中')
    update({ example: [c.example, line].filter(Boolean).join('\n\n') })
    toast('已收入对话示例')
  }

  const user = desk.user || '我'

  return (
    <section className="chat">
      <div className="chatTop row">
        <h2>试聊</h2>
        <Icon title="历史试聊记录" disabled={!!busy} onClick={() => open('会话记录')}>
          <FolderClock />
        </Icon>
        <span className="grow" />
        {models.profiles.length > 1 ? (
          <select
            className="modelPicker"
            aria-label="切换试聊模型"
            disabled={!!busy}
            title={model.Model || model.Name}
            value={model.Id}
            onChange={(e) => (e.target.value ? select(e.target.value) : open('模型方案'))}
          >
            {models.profiles.map((p) => (
              <option key={p.Id} value={p.Id}>
                {p.Name}
              </option>
            ))}
            <option value="">管理模型方案…</option>
          </select>
        ) : (
          <button
            className="modelPicker"
            disabled={!!busy}
            onClick={() => open('模型方案')}
            title={model.Model || model.Name}
          >
            {model.Name}
            <ChevronRight />
          </button>
        )}
      </div>

      <div className="log scroll" ref={log}>
        {c.greeting ? (
          <div className="message">
            <Portrait who={c} />
            <div>
              <div className="bubble">{formatReply(expand(c.greeting, c, user))}</div>
            </div>
          </div>
        ) : (
          !c.chat.length && <div className="emptyNote">输入第一句话，看看对方如何回应</div>
        )}

        {c.chat.map((m, i) => {
          const ai = m.role === 'assistant'
          const choices = m.alternatives || [],
            pos = m.index || 0
          const comparing = ai && choices.length > 1 && compareId === m.id
          const prevIdx = pos > 0 ? pos - 1 : choices.length - 1
          return (
            <div className={'message' + (ai ? '' : ' me')} key={m.id}>
              {ai && <Portrait who={c} />}
              <div>
                <div className="author">
                  {ai ? c.name : user}
                  <small>
                    {new Date(m.at).toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit' })}
                  </small>
                  {choices.length > 1 && (
                    <small className="via" title={m.sources?.[pos]}>
                      {m.sources?.[pos]}
                    </small>
                  )}
                </div>

                {comparing ? (
                  <div className="abCompareGrid">
                    {[prevIdx, pos].map((idx) => (
                      <div key={idx} className={'abCard' + (idx === pos ? ' active' : '')}>
                        <div>
                          <div className="abCardHead">
                            <span>第 {idx + 1} 版回复</span>
                            <span>{m.sources?.[idx] || ''}</span>
                          </div>
                          <div className="abCardBody">{formatReply(choices[idx])}</div>
                        </div>
                        <button
                          disabled={!!busy}
                          className={idx === pos ? 'primary' : 'outline'}
                          onClick={() => {
                            change(m.id, { content: choices[idx], index: idx, star: m.stars?.[idx] })
                            setCompareId('')
                          }}
                        >
                          用这一句
                        </button>
                      </div>
                    ))}
                  </div>
                ) : (
                  <div className="bubble">
                    {edit === m.id ? (
                      <>
                        <textarea
                          aria-label="修改对话"
                          value={text}
                          rows={4}
                          onChange={(e) => write(e.target.value)}
                        />
                        <div className="row end">
                          <button onClick={() => editing('')}>取消</button>
                          <button
                            className="primary"
                            disabled={!text.trim()}
                            onClick={() => {
                              change(m.id, {
                                content: text,
                                alternatives: choices.length
                                  ? choices.map((v, k) => (k === pos ? text : v))
                                  : undefined,
                              })
                              editing('')
                            }}
                          >
                            保存
                          </button>
                        </div>
                      </>
                    ) : ai ? (
                      formatReply(m.content)
                    ) : (
                      m.content
                    )}
                    <div className="msgActions row">
                      {choices.length > 1 && (
                        <>
                          <Icon
                            title="上个回复"
                            disabled={!pos || !!busy}
                            onClick={() =>
                              change(m.id, {
                                content: choices[pos - 1],
                                index: pos - 1,
                                star: m.stars?.[pos - 1],
                              })
                            }
                          >
                            <ChevronLeft />
                          </Icon>
                          <span>
                            {pos + 1}/{choices.length}
                          </span>
                          <Icon
                            title="下个回复"
                            disabled={pos === choices.length - 1 || !!busy}
                            onClick={() =>
                              change(m.id, {
                                content: choices[pos + 1],
                                index: pos + 1,
                                star: m.stars?.[pos + 1],
                              })
                            }
                          >
                            <ChevronRight />
                          </Icon>
                          <Icon title="并排对比回复" disabled={!!busy} onClick={() => setCompareId(m.id)}>
                            <Columns2 />
                          </Icon>
                        </>
                      )}
                      <span className="grow" />
                      {ai && (
                        <>
                          {desk.voice && (
                            <Icon
                              title={desk.voice === 'external' ? '发送给本机工具' : '朗读这句'}
                              onClick={() => speak(desk, c.name, m.content).catch(report)}
                            >
                              <Volume2 />
                            </Icon>
                          )}
                          <Icon title="重新生成" disabled={!!busy} onClick={() => send(m.id)}>
                            <RefreshCw />
                          </Icon>
                          <Icon
                            title={m.star ? '取消收藏' : '收藏回复'}
                            onClick={() =>
                              change(m.id, {
                                star: !m.star,
                                stars: (m.stars || [false]).map((s, k) => (k === pos ? !m.star : s)),
                              })
                            }
                          >
                            <Star fill={m.star ? 'currentColor' : 'none'} />
                          </Icon>
                          <Icon title="收入对话示例" onClick={() => collect(m, i)}>
                            <MessageSquarePlus />
                          </Icon>
                          <Icon title="按这句改人设" disabled={!!busy} onClick={() => revise(m.id)}>
                            <Sparkles />
                          </Icon>
                        </>
                      )}
                      <Icon
                        title="编辑这句话"
                        disabled={!!busy}
                        onClick={() => {
                          editing(m.id)
                          write(m.content)
                        }}
                      >
                        <PenLine />
                      </Icon>
                    </div>
                  </div>
                )}
              </div>
            </div>
          )
        })}

        {busy && (
          <p className="row muted">
            <LoaderCircle className="spin" />
            {c.name} 正在回应…
          </p>
        )}
        {error && (
          <p className="error">
            {error}{' '}
            <button className="outline" onClick={() => open('模型方案')}>
              检查模型
            </button>
          </p>
        )}
      </div>

      <div className="compose row">
        <textarea
          rows={1}
          ref={area}
          aria-label="输入消息"
          autoFocus={page === '试聊'}
          placeholder={
            c.chat.at(-1)?.role === 'user' && !busy
              ? '点发送重试，或继续输入…'
              : '输入你想说的话，按回车发送…'
          }
          value={input}
          onChange={(e) => set(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
              e.preventDefault()
              void send()
            }
          }}
        />
        {busy ? (
          <Icon
            title="停止生成"
            className="primary"
            onClick={() => {
              job.current = ''
              start('')
              call('cancel', { token: busy }).catch(report)
            }}
          >
            <Square />
          </Icon>
        ) : (
          <Icon
            className="primary"
            title="发送"
            onClick={() => send()}
            disabled={!input.trim() && c.chat.at(-1)?.role !== 'user'}
          >
            <SendHorizontal />
          </Icon>
        )}
      </div>
    </section>
  )
}

export function Sessions() {
  const { c, close, update } = useStudio()
  const kept = c.chat.length ? [{ at: Date.now(), chat: c.chat }, ...c.sessions] : c.sessions
  return (
    <Panel title="历史试聊记录">
      <button
        className="outline"
        disabled={!c.chat.length}
        onClick={() => {
          update({ chat: [], sessions: kept })
          close()
        }}
      >
        <MessageSquarePlus />
        保存当前对话，另起一段
      </button>
      {c.sessions.map((s) => (
        <button
          key={s.at}
          className="option"
          onClick={() => {
            update({ chat: s.chat, sessions: kept.filter((v) => v !== s) })
            close()
          }}
        >
          <Clock3 />
          {displayDate(s.at)}　{s.chat[0].content.slice(0, 18)}
          <ChevronRight />
        </button>
      ))}
      <Rule />
      <h3>收藏的回复</h3>
      {kept
        .flatMap((s) => s.chat)
        .flatMap((m) =>
          m.alternatives
            ? m.alternatives.flatMap((content, i) => (m.stars?.[i] ? [{ id: m.id + '-' + i, content }] : []))
            : m.star
              ? [{ id: m.id, content: m.content }]
              : [],
        )
        .map((m) => (
          <p className="excerpt" key={m.id}>
            {m.content}
          </p>
        ))}
    </Panel>
  )
}

export function Versions() {
  const { c, update, close, toast } = useStudio()
  const [name, set] = useState(''),
    [id, pick] = useState('')
  const selected = c.versions.find((v) => v.id === id)
  return (
    <Panel title="历史版本" wide>
      <form
        className="row"
        onSubmit={(e) => {
          e.preventDefault()
          update({ versions: snapshot(c, name.trim() || '手动保存') })
          set('')
          toast('已保存当前设定')
        }}
      >
        <input
          placeholder="给这个版本起个名字（比如：故人重逢版）"
          value={name}
          onChange={(e) => set(e.target.value)}
        />
        <button className="primary">保存当前版本</button>
      </form>
      {!c.versions.length && (
        <p className="muted">这里会自动保存你手动留档的版本，以及每次让 AI 改写前的原稿。</p>
      )}
      {c.versions.map((v) => (
        <div key={v.id}>
          <button className="option" onClick={() => pick(v === selected ? '' : v.id)}>
            <Clock3 />
            {v.title}
            <small>{displayDate(v.at)}</small>
            <ChevronRight />
          </button>
          {v === selected && (
            <div className="block">
              <p>
                {v.data.name}　·　{v.data.title}
              </p>
              <p className="excerpt">{v.data.background}</p>
              <p className="excerpt">{v.data.style}</p>
              <small>
                {v.data.book.length} 条世界书 · {v.data.blocks.length} 个提示词模块
              </small>
              <div className="row end">
                <button
                  className="outline"
                  onClick={() => {
                    update({
                      ...v.data,
                      // Data from older snapshots may omit optional properties entirely.
                      custom: v.data.custom,
                      portrait: v.data.portrait,
                      tone: v.data.tone,
                      ...(v.npc !== c.npc ? { gameFields: c.gameFields, lang: c.lang } : {}),
                      versions: snapshot(c, '恢复前的原稿'),
                    })
                    close()
                    toast('已恢复该版本，原稿已留档')
                  }}
                >
                  <RotateCcw />
                  恢复此版
                </button>
              </div>
            </div>
          )}
        </div>
      ))}
    </Panel>
  )
}

export function Inspire() {
  const { c, refMsg, update, close, create, setRetry, model, toast } = useStudio()
  const fresh = refMsg.startsWith('new:')
  const subject = fresh ? person({ name: refMsg.slice(4) }) : c
  const item = c.chat.find((m) => m.id === refMsg)
  const [request, set] = useState(''),
    [busy, start] = useState(''),
    [error, err] = useState(''),
    [raw, show] = useState('')
  const [result, put] = useState<ReturnType<typeof parseProposal>>(),
    [selected, check] = useState<string[]>([])

  function dismiss() {
    if (busy) void call('cancel', { token: busy }).catch(() => {})
    close()
  }

  async function ask() {
    const token = uid()
    start(token)
    err('')
    show('')
    try {
      const data = await call<string>(
        'chat',
        { messages: propose(subject, request, item?.content || '') },
        token,
      )
      try {
        const res = parseProposal(data)
        put(res)
        check([...res.keys, ...(res.lore ? ['lore'] : [])])
      } catch {
        show(data)
        err('模型没按约定返回人物字段。可以重试或复制下方原文。')
      }
    } catch (e) {
      err(failText(e))
    } finally {
      start('')
    }
  }

  function apply(retryAfter = false) {
    if (!result) return
    const changes: Partial<Person> = {}
    for (const k of result.keys) if (selected.includes(k)) changes[k] = result.data[k]
    if (result.lore && selected.includes('lore')) changes.book = [...subject.book, result.lore]
    if (fresh) create({ ...subject, ...changes, name: changes.name || subject.name || '未题名' })
    else {
      update({ ...changes, versions: snapshot(c, 'AI 改写前') })
      close()
      if (retryAfter) setRetry(refMsg)
    }
    toast('已采用选中的设定')
  }

  return (
    <Panel
      title={fresh ? '一句话造人' : item ? '按这句回复调整人设' : '让 AI 帮我改写'}
      wide
      onClose={dismiss}
    >
      {!fresh && <ToolEdit />}
      {item && <div className="excerpt">{item.content}</div>}
      <Field
        autoFocus
        name={fresh ? '描述你想创建的人物' : '你想怎么调整？'}
        value={request}
        change={set}
        rows={3}
        placeholder={
          fresh
            ? '例如：在荒山开茶铺的前朝女官，见到旧识却装作不认识。'
            : '例如：让她少些客气，说话更含蓄，用行动表达关心。'
        }
      />
      <div className="row">
        <small>
          当前模型：{model.Name}　{model.Model}
        </small>
        <span className="grow" />
        <button className="outline" disabled={!request.trim() || !!busy} onClick={ask}>
          {busy ? <LoaderCircle className="spin" /> : <Sparkles />}
          {busy ? '正在生成…' : result ? '再写一版' : '生成建议'}
        </button>
      </div>
      {error && <p className="error">{error}</p>}
      {raw && <pre>{raw}</pre>}
      {result && (
        <>
          {[...result.keys, ...(result.lore ? ['lore'] : [])].map((key) => {
            const k = key as Key
            return (
              <section className="diff" key={key}>
                <label className="check">
                  <input
                    type="checkbox"
                    checked={selected.includes(k)}
                    onChange={() =>
                      check(selected.includes(k) ? selected.filter((a) => a !== k) : [...selected, k])
                    }
                  />
                  {labels[k] || '新增世界书'}
                </label>
                {!fresh && c[k] && <p className="muted">{c[k]}</p>}
                <p>{result.data[k] || result.lore?.Name + ' · ' + result.lore?.Content}</p>
              </section>
            )
          })}
          <div className="row end sticky">
            <button className="outline" onClick={() => apply()} disabled={!selected.length || !!busy}>
              采用所选
            </button>
            {item && (
              <button className="primary" disabled={!selected.length || !!busy} onClick={() => apply(true)}>
                采用并重说一句
              </button>
            )}
          </div>
        </>
      )}
    </Panel>
  )
}
