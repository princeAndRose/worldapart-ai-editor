import { useEffect, useState } from 'react'
import {
  ArrowRight,
  Copy,
  ChevronRight,
  FolderSearch,
  Link2,
  LoaderCircle,
  Power,
  Search,
  Unlink,
} from 'lucide-react'
import { call, failText } from './bridge'
import { person, library, type NPC, type GameField } from './data'
import { Field, Header, Panel, PersonSelect, Portrait, Rule, useStudio } from './ui'

type Status = {
  located: boolean
  root: string
  enabled: boolean
  running: boolean
  waitSynced: boolean
  backup?: string
}

function avatar(n: NPC, map: Record<string, string>) {
  const f = map[n.Portrait?.toLowerCase()]
  return f ? './portraits/' + f : undefined
}

export const fields = (id: number, lang = 'zh-Hans') => call<GameField[]>('fields', { id, lang })

export async function copyNPC(n: NPC, lang = 'zh-Hans') {
  const values = await fields(n.Id, lang)
  const get = (k: string) => values.find((e) => e.name === k)?.value || ''
  return person({
    npc: n.Id,
    pendingOpening: (library.localOpenings ?? library.localArt) === false ? n.Id : undefined,
    lang,
    name: n.Name,
    title: n.Title || '',
    origin: '游戏改写',
    background: get('propPlot'),
    style: get('speakStyle'),
    portrait: avatar(n, library.avatars),
    greeting: library.intros[n.Id]?.[lang] || '',
    gameFields: Object.fromEntries(
      values.filter((f) => !['propPlot', 'speakStyle'].includes(f.name)).map((f) => [f.name, f.value]),
    ),
  })
}

function useCatalog() {
  const [items, set] = useState<NPC[]>([]),
    [error, err] = useState('')
  useEffect(() => {
    call<NPC[]>('catalog')
      .then(set)
      .catch((e) => err(failText(e)))
  }, [])
  return { items, map: library.avatars, error }
}

export function ChoosePortrait({ onSelect }: { onSelect: (portrait: string) => void }) {
  const catalog = useCatalog()
  const items = catalog.items.filter((n) => avatar(n, catalog.map))
  return (
    <Picker pickingArt catalog={{ ...catalog, items }} choose={(n) => onSelect(avatar(n, catalog.map)!)} />
  )
}

type Catalog = ReturnType<typeof useCatalog>

function Picker({
  catalog,
  choose,
  pickingArt,
}: {
  catalog: Catalog
  choose: (n: NPC) => void
  pickingArt?: boolean
}) {
  const [q, search] = useState(''),
    [limit, more] = useState(48)
  const list = catalog.items.filter((n) =>
    (n.Name + ' ' + n.Title + ' ' + n.Id + ' ' + n.SearchNames)
      .toLowerCase()
      .includes(q.toLowerCase().trim()),
  )
  return (
    <>
      <div className="search">
        <Search />
        <input
          autoFocus
          aria-label="搜索游戏人物"
          value={q}
          placeholder="搜索姓名、身份或编号…"
          onChange={(e) => {
            search(e.target.value)
            more(48)
          }}
        />
        <small>{list.length} 人</small>
      </div>
      {catalog.error ? (
        <p className="error">{catalog.error}</p>
      ) : !catalog.items.length ? (
        <LoaderCircle className="spin" />
      ) : (
        <div className="npcs">
          {list.slice(0, limit).map((n) => (
            <button key={n.Id} onClick={() => choose(n)}>
              {avatar(n, catalog.map) ? (
                <img alt="" loading="lazy" src={avatar(n, catalog.map)} />
              ) : (
                <b>{n.Name[0]}</b>
              )}
              <span>
                {n.Name}
                <small>
                  {n.Title || n.Id}{' '}
                  {pickingArt
                    ? library.figures[catalog.map[n.Portrait.toLowerCase()]]
                      ? ''
                      : '· 仅头像'
                    : n.BackgroundOnly
                      ? '· 仅背景'
                      : ''}
                </small>
              </span>
            </button>
          ))}
          {list.length > limit && <button onClick={() => more(limit + 80)}>加载更多</button>}
        </div>
      )}
    </>
  )
}

export function FromGame() {
  const { fromNpc } = useStudio()
  const [lang, set] = useState('zh-Hans')
  return (
    <Panel title="从游戏人物改写" wide>
      <div className="row">
        <Language lang={lang} set={set} />
        <small>点击任意游戏人物即可复制到案头开始改写</small>
      </div>
      <Picker catalog={useCatalog()} choose={(n) => fromNpc(n, lang)} />
    </Panel>
  )
}

export function GameFields() {
  const { c, update } = useStudio()
  const [list, put] = useState<GameField[]>([]),
    [error, err] = useState('')
  useEffect(() => {
    let current = true
    put([])
    err('')
    if (c.npc != null)
      fields(c.npc, c.lang)
        .then((f) => {
          if (current) put(f.filter((v) => !['propPlot', 'speakStyle'].includes(v.name)))
        })
        .catch((e) => {
          if (current) err(failText(e))
        })
    return () => {
      current = false
    }
  }, [c.npc, c.lang])
  return (
    <>
      {error && <p className="error">{error}</p>}
      {list.length === 0 && <p className="muted">该人物可编辑的主要内容都在「基础设定」中。</p>}
      {list.map((f) => {
        const change = (s: string) => update({ gameFields: { ...c.gameFields, [f.name]: s } })
        const value = c.gameFields[f.name] ?? f.value
        return f.name === 'usePersonalIntimacyAttitude' ? (
          <label key={f.key} className="check">
            <input
              type="checkbox"
              checked={value === 'true'}
              onChange={(e) => change(String(e.target.checked))}
            />
            {f.title}
          </label>
        ) : (
          <Field frameless name={f.title} key={f.key} value={value} change={change} rows={3} />
        )
      })}
    </>
  )
}

function Language({ lang, set }: { lang: string; set: (s: string) => void }) {
  return (
    <select aria-label="游戏语言" value={lang} onChange={(e) => set(e.target.value)}>
      <option value="zh-Hans">简体中文</option>
      <option value="zh-Hant">繁體中文</option>
      <option value="en-US">English</option>
    </select>
  )
}

export function Bind() {
  const { c, update, close, toast, setTab } = useStudio()
  const catalog = useCatalog()
  const [id, pick] = useState<number | undefined>(c.npc),
    [lang, set] = useState(c.lang),
    [list, put] = useState<GameField[]>([]),
    [selected, select] = useState<string[]>([]),
    [busy, wait] = useState(false),
    [error, err] = useState(''),
    [done, finish] = useState<Status>()
  const [mapName, map] = useState(false),
    [reset, restore] = useState(false)
  const [example, include] = useState(false),
    [scenario, background] = useState(false)
  const npc = catalog.items.find((n) => n.Id === id)

  useEffect(() => {
    put([])
    select([])
    err('')
    restore(false)
    map(false)
    include(false)
    background(false)
    if (id === undefined) return
    let current = true
    fields(id, lang)
      .then((f) => {
        if (current) {
          put(f)
          select(
            f
              .filter((v) => (v.name === 'propPlot' && c.background) || (v.name === 'speakStyle' && c.style))
              .map((v) => v.key),
          )
        }
      })
      .catch((e) => {
        if (current) err(failText(e))
      })
    return () => {
      current = false
    }
  }, [id, lang])

  const related = c.npc === id && c.lang === lang

  function remember() {
    update({ npc: id, lang, gameFields: related ? c.gameFields : {} })
    setTab('基础设定')
  }

  const changes = list.flatMap((f) => {
    const body =
      f.name === 'propPlot'
        ? [c.background, scenario && c.scenario].filter(Boolean).join('\n\n')
        : f.name === 'speakStyle'
          ? [c.style, example && c.example].filter(Boolean).join('\n\n')
          : related
            ? c.gameFields[f.name]
            : undefined
    if (body === undefined && !reset) return []
    const mapped = mapName && npc && c.name ? (body || '').replaceAll(c.name, () => npc.Name) : body || ''
    const value = reset
      ? f.original
      : mapped.replace(/\{\{char\}\}/gi, () => npc?.Name || c.name).replace(/\{\{user\}\}/gi, '你')
    return value === f.value ? [] : [{ key: f.key, title: f.title, value, before: f.value }]
  })

  const chosen = changes.filter((f) => selected.includes(f.key))

  async function apply() {
    wait(true)
    err('')
    try {
      const res = await call<Status>('apply', { changes: chosen })
      remember()
      finish(res)
    } catch (e) {
      err(failText(e))
    } finally {
      wait(false)
    }
  }

  return (
    <Panel title={done ? '已写入游戏' : '应用到游戏人物'} wide saving={busy}>
      {done ? (
        <>
          <h2>
            {c.name}　→　{npc?.Name}
          </h2>
          <p>已更新 {chosen.length} 项内容。重新启动游戏后即生效。</p>
          {done.backup && <p className="path">写入前的补丁备份位置为 {done.backup}</p>}
          <button className="primary" onClick={close}>
            完成
          </button>
        </>
      ) : id === undefined ? (
        <Picker catalog={catalog} choose={(n) => pick(n.Id)} />
      ) : (
        <>
          <div className="row wrap">
            <h3>{c.name}</h3>
            <ArrowRight />
            <h3>{npc?.Name || id}</h3>
            <button className="outline" onClick={() => pick(undefined)}>
              更换目标人物
            </button>
            <span className="grow" />
            <Language lang={lang} set={set} />
          </div>
          <p className="muted">
            只写入勾选的条目，游戏里保留原人物的姓名和外观。
            {npc?.BackgroundOnly ? '该人物仅支持修改背景。' : ''}
          </p>
          <div className="row wrap">
            {npc && npc.Name !== c.name && (
              <label className="check">
                <input type="checkbox" checked={mapName} disabled={reset} onChange={() => map(!mapName)} />
                把文中姓名替换为{npc.Name}
              </label>
            )}
            {c.scenario && (
              <label className="check">
                <input type="checkbox" checked={scenario} onChange={() => background(!scenario)} />
                将相遇与关系并入背景
              </label>
            )}
            {c.example && !npc?.BackgroundOnly && (
              <label className="check">
                <input type="checkbox" checked={example} onChange={() => include(!example)} />
                将对话示例并入说话方式
              </label>
            )}
          </div>
          <label className="check">
            <input
              type="checkbox"
              checked={reset}
              onChange={() => {
                restore(!reset)
                select([])
              }}
            />
            恢复为游戏原版文字
          </label>
          {changes.map((f) => (
            <section className="diff" key={f.key}>
              <label className="check">
                <input
                  type="checkbox"
                  checked={selected.includes(f.key)}
                  onChange={() =>
                    select(
                      selected.includes(f.key) ? selected.filter((s) => s !== f.key) : [...selected, f.key],
                    )
                  }
                />
                {f.title}
              </label>
              <details>
                <summary>查看写入前的内容</summary>
                <p className="muted">{f.before || '空白'}</p>
              </details>
              <p>{f.value || '清空此项'}</p>
            </section>
          ))}
          {!changes.length && list.length > 0 && <p className="muted">当前设定与游戏内容一致，无需写入。</p>}
          {(catalog.error || error) && <p className="error">{catalog.error || error}</p>}
          <div className="row end sticky">
            <button
              className="outline"
              disabled={!npc || busy}
              onClick={() => {
                remember()
                close()
                toast('已保存本地绑定')
              }}
            >
              仅绑定，暂不写入
            </button>
            <button className="primary" disabled={!chosen.length || busy || !npc} onClick={apply}>
              写入所选 {chosen.length} 项
            </button>
          </div>
        </>
      )}
    </Panel>
  )
}

export function Templates() {
  const { toast } = useStudio()
  const [lang, set] = useState('zh-Hans'),
    [list, put] = useState<GameField[]>([]),
    [id, pick] = useState(0),
    [draft, type] = useState<Record<string, string>>({}),
    [saving, setSaving] = useState(false),
    [error, err] = useState('')

  useEffect(() => {
    let ok = true
    put([])
    pick(0)
    err('')
    fields(-2, lang)
      .then((v) => {
        if (ok) put(v)
      })
      .catch((e) => {
        if (ok) err(failText(e))
      })
    return () => {
      ok = false
    }
  }, [lang])

  const f = list[id]
  const changes = list
    .filter((v) => draft[v.key] !== undefined && draft[v.key] !== v.value)
    .map((v) => ({ key: v.key, value: draft[v.key], before: v.value }))

  async function save() {
    setSaving(true)
    try {
      await call('apply', { changes })
      put(list.map((v) => ({ ...v, value: draft[v.key] ?? v.value })))
      err('')
      toast('已更新游戏全局提示词')
    } catch (e) {
      err(failText(e))
    } finally {
      setSaving(false)
    }
  }

  return (
    <Panel title="游戏全局提示词" wide saving={saving}>
      <div className="row wrap">
        <Language lang={lang} set={set} />
        <select value={id} onChange={(e) => pick(+e.target.value)} aria-label="全局提示词">
          {list.map((e, i) => (
            <option key={e.key} value={i}>
              {e.title}
              {draft[e.key] !== undefined && draft[e.key] !== e.value ? ' *' : ''}
            </option>
          ))}
        </select>
      </div>
      {f && (
        <>
          <p className="muted">
            {f.name}　{f.hint && '请保留变量：' + f.hint}
          </p>
          <textarea
            rows={12}
            aria-label="模板内容"
            value={draft[f.key] ?? f.value}
            onChange={(e) => type({ ...draft, [f.key]: e.target.value })}
          />
          <div className="row wrap">
            <button className="outline" onClick={() => type({ ...draft, [f.key]: f.original })}>
              填入游戏原版
            </button>
            <span className="grow" />
            <small>当前语言 · 影响游戏内全部人物</small>
            <button className="primary" disabled={!changes.length} onClick={save}>
              写入 {changes.length} 项
            </button>
          </div>
        </>
      )}
      {error && <p className="error">{error}</p>}
    </Panel>
  )
}

export function Game() {
  const { c, update, open, popup, model, models, setModels, toast, report } = useStudio()
  const address = 'http://127.0.0.1:' + models.port + '/v1'
  const [s, put] = useState<Status>(),
    [error, err] = useState(''),
    [busy, setBusy] = useState(false)

  const synced = !error && !models.error && !!s?.enabled && s.waitSynced
  const syncText = models.error
    ? '方案读取失败'
    : error
      ? '同步状态未知'
      : !s
        ? '正在读取状态…'
        : !s.enabled
          ? '补丁未启用，暂不同步'
          : synced
            ? '已同步到游戏补丁'
            : models.waitDeferred
              ? '退出游戏后同步'
              : '补丁尚未同步'

  async function run(type: string) {
    setBusy(true)
    try {
      const data = await call<Status>(type, { changes: [] })
      put(data)
      err('')
      if (type === 'locate' && data.located && data.root !== s?.root)
        toast('已定位游戏。重启灵枢后刷新人物、模板和立绘。')
      if (type === 'apply' || type === 'disable')
        toast(type === 'apply' ? '已写入游戏补丁' : '已停用游戏补丁')
    } catch (e) {
      err(failText(e))
    } finally {
      setBusy(false)
    }
  }

  useEffect(() => {
    if (!popup) void run('status')
  }, [popup, models.waitDeferred, model.Id, model.WaitSeconds])

  return (
    <main className="room">
      <Header title="游戏联动" sub="把写好的人物设定写入《不问凡尘》，或开启本机代理转发游戏对话">
        <button className="outline" disabled={busy} onClick={() => run('locate')}>
          <FolderSearch />
          定位游戏目录
        </button>
      </Header>

      <div className="topoCard">
        <div className="topoNode">
          <div className="topoTitle">不问凡尘</div>
          <div className={'topoState' + (!error && s?.enabled ? ' ok' : '')}>
            {error
              ? '请刷新状态'
              : s
                ? s.enabled
                  ? '补丁已启用'
                  : '补丁未启用'
                : '正在读取状态…'}
          </div>
        </div>
        <div className="topoWire">
          <div className={'topoWireLine' + (models.running ? ' ok' : '')} />
          <span>本机转发</span>
        </div>
        <div className="topoNode">
          <div className="topoTitle">灵枢代理</div>
          <div className={'topoState' + (models.running ? ' ok' : ' gold')}>
            {models.running ? `运行中 · 端口 ${models.port}` : '未启动'}
          </div>
        </div>
        <div className="topoWire">
          <div className={'topoWireLine' + (models.running ? ' ok' : '')} />
          <span>当前方案</span>
        </div>
        <div className="topoNode">
          <div className="topoTitle">模型方案</div>
          <div className={'topoState' + (synced ? ' ok' : '')}>{syncText}</div>
        </div>
      </div>

      <div className="game scroll">
        <div className="paper">
          <h2>人物绑定</h2>
          <div className="row binding">
            <Portrait who={c} />
            <div className="grow">
              <div className="row wrap">
                <PersonSelect />
                <Link2 />
                <span>{c.npc != null ? '游戏编号 ' + c.npc : '尚未绑定'}</span>
              </div>
              <small>{c.title || c.origin}</small>
            </div>
          </div>
          <div className="row wrap">
            <button className="primary" onClick={() => open('绑定')}>
              预览并写入游戏
            </button>
            {c.npc != null && (
              <button className="outline" onClick={() => update({ npc: undefined, gameFields: {} })}>
                <Unlink />
                解除本地绑定
              </button>
            )}
          </div>
          <button className="option" onClick={() => open('游戏人物')}>
            从游戏读取人物进行改写
            <ChevronRight />
          </button>
          <button className="option" onClick={() => open('游戏模板')}>
            编辑游戏全局提示词
            <ChevronRight />
          </button>
        </div>

        <div className="paper">
          <h2>游戏补丁</h2>
          {library.localArt === false && (
            <p className="muted">
              {s?.located
                ? '暂未读到立绘，当前使用头像。更新游戏或重新定位后，请重启灵枢。'
                : '当前使用头像。定位游戏目录后，重启灵枢可读取对话立绘和开场白。'}
            </p>
          )}
          {error && <p className="error">{error}</p>}
          {!s && error && (
            <button className="outline" disabled={busy} onClick={() => run('status')}>
              刷新状态
            </button>
          )}
          {s && (
            <>
              <p>
                {s.located ? '已定位游戏目录' : '请选择游戏目录'}　·　{s.enabled ? '已启用' : '未启用'}　
                {s.running ? '（游戏运行中）' : ''}
              </p>
              <p className="path">{s.root}</p>
              {!s.enabled && <p className="muted">启用后会自动应用已保存的人物设定与等待时间。</p>}
              {s.enabled && !s.waitSynced && (
                <p className="muted">
                  {models.waitDeferred
                    ? '游戏退出后会自动同步新的等待时间。'
                    : '游戏补丁与当前模型等待时间尚未同步。'}
                </p>
              )}
              <div className="row wrap" style={{ marginTop: 8 }}>
                {(!s.enabled || !s.waitSynced) && (
                  <button
                    className="primary"
                    disabled={busy || !s.located || s.running}
                    onClick={() => run('apply')}
                  >
                    {s.enabled ? '同步补丁' : '启用补丁'}
                  </button>
                )}
                <button className="outline" disabled={busy} onClick={() => run('status')}>
                  刷新状态
                </button>
                {s.enabled && (
                  <button className="outline" disabled={busy || s.running} onClick={() => run('disable')}>
                    停用补丁
                  </button>
                )}
              </div>
            </>
          )}
          <Rule />
          <h2 style={{ marginTop: 14 }}>本机代理</h2>
          <p className="muted">
            在游戏设置里填入下方地址，启动代理即可使用灵枢中选定的模型方案。退出灵枢后代理会自动停止。
          </p>
          <pre>{address}</pre>
          <div className="row wrap">
            <button
              className={models.running ? 'outline' : 'primary'}
              onClick={() => call<typeof models>('proxy').then(setModels).catch(report)}
            >
              <Power />
              {models.running ? '关闭代理' : '启动代理'}
            </button>
            <button
              className="outline"
              onClick={() =>
                navigator.clipboard
                  .writeText(address)
                  .then(() => toast('已复制代理地址'))
                  .catch(report)
              }
            >
              <Copy />
              复制地址
            </button>
          </div>
        </div>
      </div>
    </main>
  )
}
