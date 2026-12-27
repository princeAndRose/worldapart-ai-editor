export const uid = () => crypto.randomUUID() as string
export const labels = {
  name: '姓名',
  title: '身份',
  quote: '题词',
  background: '人物背景',
  style: '性格与话风',
  greeting: '开场白',
  scenario: '相遇与关系',
  example: '对话示例',
  memory: '私人记忆',
}
export type Key = keyof typeof labels
export type Bio = Record<Key, string>
export type Block = { id: string; name: string; body: string; on: boolean }
export type Lore = {
  Id: string
  Name: string
  Content: string
  Keywords: string
  Enabled: boolean
  Always: boolean
  Priority: number
  Scope: string
  Secondary: string
  Logic: number
  MatchAll: boolean
  CaseSensitive: boolean
  SystemMatch: string
}
export type Msg = {
  id: string
  role: 'user' | 'assistant'
  content: string
  at: number
  star?: boolean
  alternatives?: string[]
  sources?: string[]
  stars?: boolean[]
  index?: number
}
export type Tone = { x: number; y: number; eth: number; traits: string[]; line: string }
export type Draft = Bio & {
  tone?: Tone
  blocks: Block[]
  book: Lore[]
  art?: string
  custom?: string
  portrait?: string
  gameFields: Record<string, string>
  lang: string
}
export type Version = { id: string; title: string; at: number; npc?: number; data: Draft }
export type Person = Draft & {
  id: string
  pendingOpening?: number
  origin: string
  npc?: number
  versions: Version[]
  chat: Msg[]
  star?: boolean
  archived?: boolean
  sessions: { at: number; chat: Msg[] }[]
}
export type Desk = {
  edition?: number
  people: Person[]
  current: string
  user: string
  still: boolean
  scale: number
  voice?: string
  readerPort?: number
  auto?: boolean
}
export type Profile = {
  Id: string
  Name: string
  Address: string
  Model: string
  WaitSeconds: number
  Temperature: number | null
  TopP: number | null
  MaxTokens: number | null
  hasKey?: boolean
  trust?: boolean
}
export type Models = {
  waitNote?: string
  waitDeferred?: boolean
  plugins?: { Id: string; Name: string; Enabled: boolean; Hooks: string[]; info: string }[]
  profiles: Profile[]
  active: string
  port: number
  running: boolean
  error?: string
}
export const model = (): Profile => ({
  Id: uid(),
  Name: 'LM Studio',
  Address: 'http://127.0.0.1:1234/v1',
  Model: '',
  WaitSeconds: 300,
  Temperature: null,
  TopP: null,
  MaxTokens: null,
})
export type NPC = {
  Id: number
  Name: string
  Title: string
  SearchNames: string
  Portrait: string
  BackgroundOnly: boolean
}
export type GameField = {
  key: string
  name: string
  title: string
  value: string
  original: string
  hint: string
}
export type Book = { Entries: Lore[]; Notices: string[] }
type GamePerson = Pick<Person, 'name' | 'title' | 'background' | 'style' | 'greeting'> & {
  npc: number
  portrait: string
}
type Library = {
  localArt?: boolean
  localOpenings?: boolean
  people: GamePerson[]
  figures: Record<string, string>
  avatars: Record<string, string>
  intros: Record<number, Record<string, string>>
}
export let library: Library
let portraits: Set<string>
export async function loadLibrary() {
  const res = await fetch('./library.json')
  if (!res.ok) throw Error('缺少游戏人物索引，请检查灵枢安装目录。')
  library = await res.json()
  portraits = new Set(Object.values(library.avatars).map((file) => './portraits/' + file))
}
// Keep the original path in the work even while its game bundle is unavailable.
export function portrait(p: Draft) {
  return p.custom || (p.portrait && portraits.has(p.portrait) ? p.portrait : undefined)
}
function figure(p: Draft) {
  const file = !p.custom && portrait(p)?.split('/').pop()
  return file ? library.figures[file] : undefined
}
export function artType(p: Draft) {
  return p.custom ? 'custom' : figure(p) ? 'figure' : portrait(p) ? 'head' : 'empty'
}
export function photo(p: Draft) {
  const file = figure(p)
  return file ? './figures/' + file : portrait(p) || './landscape.png'
}
export const blankLore = (name = '新条目', keys = '', content = ''): Lore => ({
  Id: uid(),
  Name: name,
  Content: content,
  Keywords: keys,
  Enabled: true,
  Always: false,
  Priority: 100,
  Scope: 'last-user',
  Secondary: '',
  Logic: 0,
  MatchAll: false,
  CaseSensitive: false,
  SystemMatch: '',
})
export function block(name: string, body: string): Block {
  return { id: uid(), name, body, on: true }
}
export function blocks() {
  return [
    block(
      '扮演原则',
      '你是{{char}}，以自己的身份与{{user}}交谈。只写你这一方的言行，不代替对方决定或说话。回应当下的情境，保持人物的口吻。',
    ),
    block('人物背景', '{{background}}'),
    block('性格与话风', '{{style}}'),
    block('情境与关系', '{{scenario}}'),
    block('世界书', '{{world}}'),
    block('私人记忆', '{{memory}}'),
    block('对话示例', '{{example}}'),
  ]
}
export function person(part: Partial<Person> = {}): Person {
  return {
    id: uid(),
    name: '',
    title: '',
    quote: '',
    background: '',
    style: '',
    greeting: '',
    scenario: '',
    example: '',
    memory: '',
    origin: '原创人物',
    book: [],
    chat: [],
    sessions: [],
    blocks: blocks(),
    versions: [],
    gameFields: {},
    lang: 'zh-Hans',
    ...part,
  }
}
export function snapshot(c: Person, title: string) {
  const { id, origin, npc, versions, chat, sessions, star, archived, pendingOpening, ...data } = c
  return [{ id: uid(), title, at: Date.now(), npc, data }, ...versions]
}
export function seeds(): Desk {
  const people = library.people.map((p) =>
    person({
      ...p,
      origin: '游戏人物',
      pendingOpening: (library.localOpenings ?? library.localArt) === false ? p.npc : undefined,
    }),
  )
  if (!people.length) people.push(person())
  return { edition: 3, people, current: people[0].id, user: '我', still: false, scale: 100 }
}

// Fingerprints of the four unmodified Preview 1/2 demos, excluding generated IDs.
// Never associate an earlier conversation, version or custom artwork with a new NPC.
const previousDemos = [
  'ac12d46fc0d53e2367793004abb90a4be25efc1506664759d5c1f3e1b22c4039',
  '9681a1364f7f9d6cf2d467746ce5cbe585659a243598be423a045d6d0b78f2f9',
  '967d761d1161ad1a00009813403e8210ba00cb75e2a25ddb271ff9b90d93f53e',
  '190aa2cbc97f80a10bc0c0491e753ceee0cd17f8ff8804d0bc67760ec43f0610',
]
async function demoIndex(p: Person) {
  if (
    !p.art ||
    p.archived ||
    p.star ||
    p.npc != null ||
    p.custom ||
    p.portrait ||
    p.versions.length ||
    Object.keys(p.gameFields).length
  )
    return -1
  const data = JSON.stringify([
    p.art,
    p.name,
    p.title,
    p.quote,
    p.background,
    p.style,
    p.greeting,
    p.scenario,
    p.example,
    p.memory,
    p.lang,
    p.origin,
    p.blocks.map((b) => [b.name, b.body, b.on]),
    p.book.map(({ Id, ...v }) => v),
  ])
  const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(data))
  return previousDemos.indexOf(
    Array.from(new Uint8Array(hash), (b) => b.toString(16).padStart(2, '0')).join(''),
  )
}
export async function upgradeDesk(desk: Desk): Promise<Desk> {
  // A first launch away from Steam may precede locating the game. Only fill untouched openings.
  if ((library.localOpenings ?? library.localArt) && desk.people.some((p) => p.pendingOpening != null)) {
    desk = {
      ...desk,
      people: desk.people.map((p) => {
        if (p.pendingOpening == null) return p
        const untouched =
          p.pendingOpening === p.npc &&
          !p.greeting &&
          !p.chat.length &&
          !p.sessions.length &&
          !p.versions.length
        return {
          ...p,
          pendingOpening: undefined,
          greeting: untouched ? library.intros[p.pendingOpening]?.[p.lang] || '' : p.greeting,
        }
      }),
    }
  }
  if ((desk.edition ?? 0) >= 3) return desk
  const people: Person[] = []
  let current = desk.current
  for (const p of desk.people) {
    const sample = library.people[await demoIndex(p)]
    if (!sample) {
      people.push(p)
      continue
    }
    const existing = desk.people.find((v) => v.npc === sample.npc && !v.archived)
    const hasHistory = p.chat.length || p.sessions.length
    const replacement = existing ?? person({ ...sample, origin: '游戏人物', id: hasHistory ? uid() : p.id })
    if (!existing) people.push(replacement)
    if (hasHistory) people.push({ ...p, archived: true })
    if (current === p.id) current = replacement.id
  }
  return { ...desk, edition: 3, people, current }
}
export const message = (role: Msg['role'], content: string): Msg => ({
  role,
  content,
  id: uid(),
  at: Date.now(),
})
export function expand(s: string, c: Person, user: string) {
  return s.replace(/\{\{(char|user)\}\}/gi, (_, k) => (k.toLowerCase() === 'char' ? c.name : user))
}
export const tokens = (s: string) =>
  s
    .split(/[,，\n\r]/)
    .map((k) => k.trim())
    .filter(Boolean)
export function matches(e: Lore, turns: Msg[], system: string) {
  if (
    !e.Enabled ||
    !e.Content.trim() ||
    (e.SystemMatch && !system.toLowerCase().includes(e.SystemMatch.toLowerCase()))
  )
    return false
  if (e.Always) return true
  const sample = turns
    .filter((m) => m.role === 'user')
    .slice(e.Scope === 'last-user' ? -1 : -5)
    .map((m) => m.content)
    .join('\n')
  const hit = (k: string) =>
    e.CaseSensitive ? sample.includes(k) : sample.toLowerCase().includes(k.toLowerCase())
  const main = tokens(e.Keywords),
    other = tokens(e.Secondary),
    n = other.filter(hit).length
  return (
    main.length > 0 &&
    (e.MatchAll ? main.every(hit) : main.some(hit)) &&
    (!other.length || [n > 0, n < other.length, n === 0, n === other.length][e.Logic])
  )
}
export function expandBlock(body: string, c: Person, user: string, world: string) {
  return expand(
    body.replace(
      /\{\{(world|background|style|scenario|example|memory|title|greeting|quote)\}\}/g,
      (_, key: Key | 'world') => (key === 'world' ? world : c[key]),
    ),
    c,
    user,
  ).trim()
}

export function context(c: Person, user: string, turns = c.chat) {
  const render = (world: string) => c.blocks.map((b) => (b.on ? expandBlock(b.body, c, user, world) : ''))
  const join = (parts: string[]) => parts.filter(Boolean).join('\n\n')
  const base = join(render(''))
  const entries = c.book.filter((e) => matches(e, turns, base)).sort((a, b) => b.Priority - a.Priority)
  const world = entries.map((e) => (e.Name ? '【' + e.Name + '】\n' : '') + e.Content).join('\n\n')
  const segments = render(world)
  const system = join(segments)
  const history = turns.slice(-30).map(({ role, content }) => ({ role, content }))
  const opening =
    c.greeting && turns.length < 30 ? [{ role: 'assistant', content: expand(c.greeting, c, user) }] : []
  return {
    system,
    entries,
    segments,
    world,
    worldIncluded: system !== base,
    messages: [...(system ? [{ role: 'system', content: system }] : []), ...opening, ...history],
  }
}
export function card(c: Person) {
  const entries = c.book.map((e, id) => ({
    id,
    keys: tokens(e.Keywords),
    secondary_keys: tokens(e.Secondary),
    name: e.Name,
    comment: e.Name,
    enabled: e.Enabled && !e.SystemMatch && !e.MatchAll && e.Scope === 'last-user',
    constant: e.Always,
    content: e.Content,
    insertion_order: e.Priority,
    case_sensitive: e.CaseSensitive,
    selective: !!e.Secondary,
    extensions: { selectiveLogic: e.Logic },
    worldApart: { systemMatch: e.SystemMatch, matchAll: e.MatchAll, scope: e.Scope },
  }))
  return {
    spec: 'chara_card_v2',
    spec_version: '2.0',
    data: {
      name: c.name,
      description: c.background,
      personality: c.style,
      scenario: c.scenario,
      first_mes: c.greeting,
      mes_example: c.example,
      creator_notes: c.quote,
      system_prompt: c.blocks.find((b) => b.name === '角色卡系统提示' && b.on)?.body || '',
      post_history_instructions: c.blocks.find((b) => b.name === '角色卡后置要求' && b.on)?.body || '',
      alternate_greetings: [],
      tags: c.title ? [c.title] : [],
      creator: '灵枢',
      character_version: '1.0',
      extensions: {},
      ...(entries.length ? { character_book: { name: c.name, entries, extensions: {} } } : {}),
    },
  }
}
export function propose(c: Person, request: string, quote: string) {
  const existing = Object.fromEntries(Object.keys(labels).map((k) => [k, c[k as Key]]))
  return [
    {
      role: 'system',
      content:
        '你是仙侠游戏的角色作者。按照要求创作或改写，只返回一个合法 JSON 对象，不写注释、解释或 Markdown。字段名必须用英文，值为简体中文字符串。只给需要修改的字段，未设定的人物则补充完整。' +
        JSON.stringify(labels) +
        '。另可填 loreName、loreKeys、loreContent，作为一条新人物世界书。对话示例用 {{user}} 和 {{char}}。',
    },
    {
      role: 'user',
      content:
        '现有设定 ' +
        JSON.stringify(existing) +
        '\n最近对话 ' +
        c.chat
          .slice(-4)
          .map((m) => m.content)
          .join('\n') +
        '\n参考回复 ' +
        quote +
        '\n创作要求 ' +
        request,
    },
  ]
}
export function parseProposal(raw: string) {
  const text = raw.replace(/<think>[\s\S]*?<\/think>/g, '')
  const data = JSON.parse(text.slice(text.indexOf('{'), text.lastIndexOf('}') + 1))
  const keys = Object.keys(labels).filter((k) => typeof data[k] === 'string' && data[k].trim()) as Key[]
  const lore =
    typeof data.loreContent === 'string' && data.loreContent
      ? blankLore(
          String(data.loreName || '新设定'),
          String(data.loreKeys || data.loreName || ''),
          data.loreContent,
        )
      : null
  if (!keys.length && !lore) throw Error('没有找到可采用的设定')
  return { keys, data: data as Bio, lore }
}
