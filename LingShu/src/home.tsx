import { Tools } from './tools'
import { useEffect, useRef, useState } from 'react'
import {
  Archive,
  ArchiveRestore,
  BookUser,
  Check,
  ChevronRight,
  Copy,
  Feather,
  ImagePlus,
  MessageCircle,
  Pencil,
  Plus,
  Search,
  Settings,
  Settings2,
  Sparkles,
  Star,
  Upload,
  Users,
} from 'lucide-react'
import { artType, card, library, person, photo, uid } from './data'
import { call, png } from './bridge'
import { characterAura, InkStageBg, MoonGate } from './aura'
import { Field, Header, Icon, nav, navLabels, Panel, Portrait, Rule, Seal, Tabs, useStudio } from './ui'
import { ChoosePortrait } from './game'

function Brand() {
  return (
    <span className="brand">
      <svg
        viewBox="0 0 92 36"
        aria-hidden="true"
        stroke="currentColor"
        strokeWidth="2.1"
        strokeLinecap="round"
        fill="none"
      >
        <path d="M2 30C17 28 21 13 30 13S43 27 55 29M35 15C45 3 45 0 58 15Q66 25 69 25M60 16C70 7 75 26 90 30" />
      </svg>
      灵枢
      <Seal text="凡尘" small />
    </span>
  )
}

export function Navbar() {
  const { page, go, open } = useStudio()
  return (
    <header className="navbar row">
      <button aria-label="回到首页" onClick={() => go('造境')}>
        <Brand />
      </button>
      <nav>
        {nav.map((t) => (
          <button key={t} className={page === t ? 'active' : ''} onClick={() => go(t)}>
            {navLabels[t]}
          </button>
        ))}
      </nav>
      <div className="links row">
        <button className="newRole" onClick={() => open('新建角色')}>
          <Plus />
          新建角色
        </button>
        <Icon title="偏好设置" onClick={() => open('偏好设置')}>
          <Settings />
        </Icon>
      </div>
    </header>
  )
}

export function Scene() {
  const { c, desk, go, open, focus, setQuickDraft } = useStudio()
  const [drafts, setDrafts] = useState<Record<string, string>>({})
  const quick = drafts[c.id] ?? ''
  function setQuick(text: string) {
    setDrafts((prev) => ({ ...prev, [c.id]: text }))
  }
  const [shift, setShift] = useState({ x: 0, y: 0 })
  const people = desk.people.filter((p) => !p.archived).sort((a, b) => Number(!!b.star) - Number(!!a.star))
  const start =
    Math.floor(
      Math.max(
        0,
        people.findIndex((p) => c.id === p.id),
      ) / 4,
    ) * 4
  const intro = c.quote || c.greeting || c.background
  const aura = characterAura(c)
  const isLongName = c.name.length > 4 || /[a-zA-Z]/.test(c.name)

  useEffect(() => {
    if (desk.still) {
      setShift({ x: 0, y: 0 })
      return
    }
    let tx = 0,
      ty = 0,
      cx = 0,
      cy = 0,
      raf = 0
    const onMove = (e: MouseEvent) => {
      tx = (e.clientX / window.innerWidth - 0.5) * 2
      ty = (e.clientY / window.innerHeight - 0.5) * 2
    }
    const tick = () => {
      cx += (tx - cx) * 0.06
      cy += (ty - cy) * 0.06
      if (Math.abs(cx - tx) > 0.002 || Math.abs(cy - ty) > 0.002) setShift({ x: cx, y: cy })
      raf = requestAnimationFrame(tick)
    }
    window.addEventListener('mousemove', onMove)
    raf = requestAnimationFrame(tick)
    return () => {
      window.removeEventListener('mousemove', onMove)
      cancelAnimationFrame(raf)
    }
  }, [desk.still])

  function quickSend(preset?: string) {
    const text = (preset ?? quick).trim()
    if (!text) return
    setQuick('')
    setQuickDraft(text)
    go('editor')
  }

  const starters =
    c.name === '苏倾盏'
      ? ['明日我便要远行北境', '这盏酒里有什么旧事？']
      : c.name === '陆浩元'
        ? ['师兄深夜还在练剑？', '可曾听闻玄一门近事？']
        : ['近来可好？', '给我讲讲你这里的故事']

  return (
    <main className="hero">
      <InkStageBg shift={shift} />
      <MoonGate className={artType(c) === 'empty' ? 'scenery' : ''} />
      {artType(c) !== 'empty' && (
        <img
          key={c.id}
          className={'heroArt ' + artType(c)}
          src={photo(c)}
          alt={c.name}
          style={
            desk.still
              ? undefined
              : { transform: `translate3d(calc(-50% + ${(shift.x * 5).toFixed(1)}px), 0, 0)` }
          }
        />
      )}

      <div className="intro" key={'intro' + c.id}>
        <div className="heroPlaque">
          <div className="heroMetaCol">
            <span className="heroMetaLine" />
            <span className="heroPlaceV">{aura.place}</span>
            <span className="heroDiamond">◆</span>
            <span className="heroTitleV">{c.title || c.origin}</span>
          </div>
          <div className="heroNameCol">
            <h1 className={isLongName ? 'long' : ''}>{c.name || '未题名'}</h1>
            <Seal text={aura.seal} />
          </div>
        </div>

        <div className="heroBody">
          <div className="heroBadges">
            <span className="heroTag lit">{c.npc != null ? '已关联游戏人物' : c.origin || '原创人物'}</span>
            {c.book.length > 0 && <span className="heroTag">关联 {c.book.length} 条世界书</span>}
            {c.versions.length > 0 && <span className="heroTag">{c.versions.length} 个历史版本</span>}
          </div>
          {intro && (
            <div className="heroQuoteWrap">
              <p>{intro.startsWith('「') ? intro : '「' + intro + '」'}</p>
              <div className="heroSubMeta">
                {c.npc != null ? `游戏编号 ${c.npc}` : '可随时绑定到游戏中的任意人物'}
              </div>
            </div>
          )}
          <div className="actions row">
            <button className="primary" onClick={() => go('editor')}>
              <Pencil />
              编辑人物
            </button>
            <button className="outline" onClick={() => go('试聊')}>
              <MessageCircle />
              开始试聊
            </button>
          </div>
        </div>
      </div>

      <div className="heroDock">
        <div className="switch">
          <button className="switchLabel" onClick={() => go('人物志')}>
            我的人物
            <span>· 查看全部</span>
            <ChevronRight />
          </button>
          <div className="thumbs row">
            {people.slice(start, start + 4).map((p) => (
              <button
                title={p.name}
                aria-label={'选择' + p.name}
                key={p.id}
                className={'rosterItem' + (p.id === c.id ? ' selected' : '')}
                onClick={() => focus(p)}
              >
                <Portrait who={p} />
                <span className="rosterName">{p.name || '未题名'}</span>
              </button>
            ))}
            <button className="plus" aria-label="新建角色" title="新建角色" onClick={() => open('新建角色')}>
              <Plus />
            </button>
            {people.length > 4 && (
              <Icon title="下一组" onClick={() => focus(people[(start + 4) % people.length])}>
                <ChevronRight />
              </Icon>
            )}
          </div>
        </div>

        <div className="quickChat">
          <div className="quickChatRow">
            <input
              aria-label="快捷试聊"
              value={quick}
              onChange={(e) => setQuick(e.target.value)}
              placeholder={`直接和${c.name || '人物'}说句话…`}
              onKeyDown={(e) => {
                if (e.key === 'Enter' && !e.nativeEvent.isComposing) {
                  e.preventDefault()
                  quickSend()
                }
              }}
            />
            <button className="primary" disabled={!quick.trim()} onClick={() => quickSend()}>
              发送
            </button>
          </div>
          <div className="quickChips">
            {starters.map((s) => (
              <button key={s} className="quickChip" onClick={() => quickSend(s)}>
                「{s}」
              </button>
            ))}
          </div>
        </div>
      </div>
    </main>
  )
}

export function NewPerson() {
  const { create, importCard, open, revise } = useStudio()
  const [name, set] = useState('')
  return (
    <Panel title="新建角色">
      <form
        onSubmit={(e) => {
          e.preventDefault()
          create(person({ name: name.trim() || '未题名' }))
        }}
      >
        <Field name="人物姓名" value={name} change={set} autoFocus placeholder="可以稍后再取名" max={60} />
        <div className="row equal">
          <button className="primary" type="submit">
            <Feather />
            从空白开始
          </button>
          <button type="button" className="outline" onClick={() => revise('new:' + name.trim())}>
            <Sparkles />
            一句话造人
          </button>
        </div>
      </form>
      <Rule />
      <button className="option" onClick={() => open('游戏人物')}>
        <Users />
        从游戏人物改写
        <ChevronRight />
      </button>
      <button className="option" onClick={importCard}>
        <Upload />
        导入角色卡 <small>PNG / JSON</small>
        <ChevronRight />
      </button>
    </Panel>
  )
}

export function Gallery() {
  const { desk, open, focus, change, c, toast } = useStudio()
  const [q, search] = useState(''),
    [filter, choose] = useState('全部')
  const people = desk.people.filter(
    (p) =>
      !!p.archived === (filter === '归档') &&
      (filter !== '收藏' || p.star) &&
      (p.name + p.title + p.origin).toLowerCase().includes(q.toLowerCase()),
  )
  return (
    <main className="room">
      <Header title="人物" sub="挑选人物进行编辑、试聊，或从游戏全部人物中导入改写">
        <button className="outline" onClick={() => open('游戏人物')}>
          <BookUser />
          游戏人物
        </button>
        <button className="primary" onClick={() => open('新建角色')}>
          <Plus />
          新建角色
        </button>
      </Header>
      <div className="row subhead">
        <Tabs items={['全部', '收藏', '归档']} value={filter} choose={choose} />
        <div className="grow" />
        <div className="search">
          <Search />
          <input placeholder="搜索姓名或身份…" value={q} onChange={(e) => search(e.target.value)} />
        </div>
      </div>
      <div className="gallery scroll">
        {people.map((p) => {
          const aura = characterAura(p)
          const quote = p.quote || p.greeting || p.background
          function toggle(key: 'archived' | 'star') {
            const rest = desk.people.find((v) => v.id !== p.id && !v.archived)
            if (key === 'archived' && !p.archived && !rest) return toast('请保留至少一位使用中的人物。')
            change({
              people: desk.people.map((v) => (v.id === p.id ? { ...v, [key]: !p[key] } : v)),
              ...(key === 'archived' && c.id === p.id && rest ? { current: rest.id } : {}),
            })
          }
          return (
            <article key={p.id} className="galleryItem">
              <div
                className="cardTopBar"
                style={{
                  background: `linear-gradient(90deg, transparent, ${aura.accent}, #C8AA70, transparent)`,
                }}
              />
              <button
                className="cardArt"
                onClick={() => (p.archived ? toggle('archived') : focus(p, 'editor'))}
              >
                <div
                  className="cardStage"
                  style={{
                    background: `radial-gradient(ellipse 80% 72% at 50% 42%, ${aura.moonHalo}, transparent 76%)`,
                  }}
                >
                  <svg className="cardMoon" viewBox="0 0 200 200" fill="none" aria-hidden="true">
                    <circle
                      cx="100"
                      cy="100"
                      r="82"
                      stroke="#C8AA70"
                      strokeOpacity="0.34"
                      strokeWidth="0.9"
                    />
                    <circle
                      cx="100"
                      cy="100"
                      r="74"
                      stroke="#C8AA70"
                      strokeOpacity="0.18"
                      strokeWidth="0.7"
                      strokeDasharray="2 6"
                    />
                  </svg>
                  <span className="cardPlace">{aura.place}</span>
                  <img src={photo(p)} alt="" loading="lazy" className={artType(p)} />
                  {quote && (
                    <div className="cardHoverQuote">
                      <p>{quote}</p>
                    </div>
                  )}
                </div>
                <div className="cardFoot">
                  <div>
                    <h2>{p.name || '未题名'}</h2>
                    <span>{p.title || p.origin}</span>
                  </div>
                  <Seal text={p.npc != null ? '已绑' : '原创'} small />
                </div>
              </button>
              <div className={'cardActions' + (p.star ? ' pinned' : '')}>
                <Icon title={p.star ? '取消收藏' : '收藏人物'} onClick={() => toggle('star')}>
                  <Star fill={p.star ? 'currentColor' : 'none'} />
                </Icon>
                <Icon title={p.archived ? '移回人物列表' : '归档人物'} onClick={() => toggle('archived')}>
                  {p.archived ? <ArchiveRestore /> : <Archive />}
                </Icon>
              </div>
            </article>
          )
        })}
        {!people.length && <p className="muted">没有匹配的人物</p>}
      </div>
    </main>
  )
}

export function Details() {
  const { c, update, popup, open, create, report, toast, desk, change } = useStudio()
  const [allArt, showAll] = useState(false)
  const upload = useRef<HTMLInputElement>(null)

  async function cover(file?: File) {
    if (!file) return
    if (file.size > 8 * 1024 * 1024) return toast('立绘请选 8 MB 以内的图片。')
    const reader = new FileReader()
    reader.onload = async () => {
      const img = new Image()
      img.src = String(reader.result)
      try {
        await img.decode()
        update({ custom: img.src })
        showAll(false)
      } catch {
        toast('无法打开这张图片')
      }
    }
    reader.readAsDataURL(file)
  }

  async function share(kind: string) {
    try {
      const ok = await call('export', {
        kind,
        name: c.name,
        data: card(c),
        png: kind === 'png' ? await png(photo(c)) : undefined,
      })
      if (ok) toast('已导出角色卡')
    } catch (e) {
      report(e)
    }
  }

  if (popup === '偏好设置')
    return (
      <Panel title="偏好设置">
        <Field
          name="试聊中的称呼"
          value={desk.user}
          change={(user) => change({ user })}
          max={60}
          placeholder="我"
        />
        <label className="row">
          字号大小
          <input
            aria-label="正文字号"
            className="goldRange grow"
            type="range"
            min="90"
            max="130"
            step={5}
            value={desk.scale}
            onChange={(e) => change({ scale: +e.target.value })}
          />
          {desk.scale}%
        </label>
        <label className="check">
          <input type="checkbox" checked={desk.still} onChange={() => change({ still: !desk.still })} />
          减少动态效果
        </label>
        <Tools />
        <Rule />
        <p className="muted">灵枢 · 不问凡尘　1.0 玄漆影月版 · Preview 4</p>
      </Panel>
    )

  if (popup === '角色卡')
    return (
      <Panel title="导出角色卡">
        <div className="summary row">
          <Portrait who={c} />
          <div>
            <h2>{c.name}</h2>
            <p className="muted">{c.title || c.origin}</p>
          </div>
        </div>
        <p className="muted">
          导出通用角色卡（含背景、性格、开场白、对话示例和 {c.book.length}{' '}
          条世界书）。私人记忆、试聊记录与游戏绑定留在本机。
        </p>
        <div className="row equal">
          <button className="primary" onClick={() => share('png')}>
            导出图片卡 (PNG)
          </button>
          <button className="outline" onClick={() => share('json')}>
            导出文本卡 (JSON)
          </button>
        </div>
        <Rule />
        <button
          className="option"
          onClick={() =>
            create({
              ...c,
              id: uid(),
              pendingOpening: undefined,
              npc: undefined,
              gameFields: {},
              origin: '原创人物',
              name: c.name + ' · 副本',
              chat: [],
              sessions: [],
              versions: [],
              star: false,
            })
          }
        >
          <Copy />
          复制为新人物
          <ChevronRight />
        </button>
      </Panel>
    )

  if (popup === '立绘')
    return (
      <Panel title="更换人物立绘" wide={allArt}>
        {allArt ? (
          <>
            <ChoosePortrait
              onSelect={(portrait) => {
                update({ portrait, custom: undefined })
                showAll(false)
              }}
            />
            <button className="option" onClick={() => showAll(false)}>
              返回常用立绘
              <ChevronRight />
            </button>
          </>
        ) : (
          <>
            <div className="artList">
              {library.people.map(({ portrait, name }) => (
                <button key={portrait} onClick={() => update({ custom: undefined, portrait })}>
                  <img alt="" src={portrait} />
                  {c.portrait === portrait && !c.custom && <Check />}
                  <span>{name}</span>
                </button>
              ))}
            </div>
            <button className="option" onClick={() => showAll(true)}>
              <BookUser />
              浏览游戏全部立绘
              <ChevronRight />
            </button>
            {c.custom && (
              <button className="option" onClick={() => update({ custom: undefined })}>
                {c.portrait ? '恢复游戏原立绘' : '移除自选图片'}
                <ChevronRight />
              </button>
            )}
          </>
        )}
        <input
          hidden
          type="file"
          ref={upload}
          accept="image/png,image/jpeg,image/webp"
          onChange={(e) => {
            void cover(e.currentTarget.files?.[0])
            e.currentTarget.value = ''
          }}
        />
        <button className="outline full" onClick={() => upload.current?.click()}>
          <ImagePlus />
          上传本地图片
        </button>
      </Panel>
    )

  return (
    <Panel title="人物基本信息">
      <Field name="人物姓名" value={c.name} change={(name) => update({ name })} max={60} />
      <Field name="身份" value={c.title} change={(title) => update({ title })} max={48} />
      <Field name="首页简介 / 题词" value={c.quote} change={(quote) => update({ quote })} max={120} />
      <button className="option" onClick={() => open('立绘')}>
        <ImagePlus />
        更换立绘
        <ChevronRight />
      </button>
      <button className="option" onClick={() => open('绑定')}>
        <Settings2 />
        {c.npc != null ? '已绑定游戏编号 · ' + c.npc : '绑定游戏人物'}
        <ChevronRight />
      </button>
    </Panel>
  )
}
