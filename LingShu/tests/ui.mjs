// Exercise the built editor offline, in a temporary browser profile. No calls to a live game or provider.
import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import { join, resolve, sep } from 'node:path'

const web = resolve('release/web')
const out = process.env.LINGSHU_SCREENSHOTS
if (out) fs.mkdirSync(out, { recursive: true })
const art = JSON.parse(fs.readFileSync(join(web, 'library.json'), 'utf8'))
const catalog = JSON.parse(fs.readFileSync('../catalog.json', 'utf8').replace(/^\uFEFF/, '')).Npcs.map(
  ({ Id, Name, Portrait, SearchNames, Title, BackgroundOnly }) => ({
    Id,
    Name,
    Portrait,
    SearchNames,
    Title,
    BackgroundOnly,
  }),
)
const browser = await chromium.launch({ channel: process.env.LINGSHU_BROWSER || 'chrome', headless: true })
const page = await browser.newPage({ viewport: { width: 1440, height: 850 } })
page.setDefaultTimeout(4000)
const errors = []
page.on('pageerror', (e) => errors.push(e.message))
page.on('console', (m) => {
  if (m.type() === 'error') errors.push(m.text())
})
const serve = (route) => {
  const url = new URL(route.request().url())
  const file = resolve(web, '.' + url.pathname)
  if (url.hostname !== 'lingshu.local' || !file.startsWith(web + sep)) return route.abort()
  if (url.pathname === '/favicon.ico') return route.fulfill({ status: 204 })
  if (!fs.existsSync(file)) return route.fulfill({ status: 404 })
  return route.fulfill({ path: file })
}
await page.route('**/*', serve)
function initBridge(catalog) {
  let receive,
    replies = 0
  const state = {
    profiles: [
      {
        Id: 'local',
        Name: 'LM Studio',
        Address: 'http://127.0.0.1:1234/v1',
        Model: 'local-test',
        WaitSeconds: 300,
        Temperature: null,
        TopP: null,
        MaxTokens: null,
        hasKey: true,
      },
    ],
    active: 'local',
    port: 18181,
    running: false,
    plugins: [],
  }
  const status = (window.statusFixture = {
    located: true,
    root: '隔离测试',
    running: false,
    enabled: false,
    waitSynced: false,
  })
  window.calls = []
  navigator.clipboard.writeText = async (text) => {
    window.copied = text
  }
  window.chrome.webview = {
    addEventListener(_, fn) {
      receive = fn
    },
    postMessage({ id, type, args }) {
      window.calls.push({ type, args })
      let value
      switch (type) {
        case 'profiles':
          value = state
          break
        case 'voices':
          value = ['测试语音']
          break
        case 'speak':
          value = true
          break
        case 'pluginImport':
          state.plugins = [
            { Name: '测试插件', Id: 'sample', Enabled: false, Hooks: ['edit-text'], info: '处理所选文字' },
          ]
          value = state
          break
        case 'pluginToggle':
          state.plugins[0].Enabled = !state.plugins[0].Enabled
          value = state
          break
        case 'pluginRemove':
          state.plugins = []
          value = state
          break
        case 'pluginEdit':
          value = args.text + ' · 插件改写'
          break
        case 'probe':
          value = ['test-a', 'test-b']
          break
        case 'test':
          value = ['OK']
          break
        case 'save':
          state.profiles = [...state.profiles.filter((p) => p.Id !== args.profile.Id), args.profile]
          state.active = args.profile.Id
          state.port = args.port
          value = state
          break
        case 'remove':
          state.profiles = state.profiles.filter((p) => p.Id !== args.id)
          value = state
          break
        case 'select':
          state.active = args.id
          value = state
          break
        case 'proxy':
          state.running = !state.running
          value = state
          break
        case 'catalog':
          value = catalog
          break
        case 'status':
          if (window.failStatus) {
            window.failStatus = false
            return setTimeout(() => receive({ data: { id, error: '测试目录暂不可用' } }), 10)
          }
          value = status
          break
        case 'disable':
          status.enabled = false
          value = status
          break
        case 'apply':
          status.enabled = true
          status.waitSynced = true
          value = status
          break
        case 'fields':
          value =
            args.id === -2
              ? [
                  {
                    key: args.lang + '-world',
                    name: 'world',
                    title: '世界观',
                    value: '游戏模板',
                    original: '原版模板',
                  },
                ]
              : ['propPlot', 'speakStyle', 'hiddenPersona'].map((name, i) => ({
                  name,
                  key: args.id + '/' + name,
                  title: ['背景', '说话方式', '隐藏设定'][i],
                  value: ['游戏背景', '游戏话风', '隐藏信息'][i],
                  original: '',
                }))
          break
        case 'open':
          value =
            args.kind === 'book'
              ? { Entries: window.importEntries || [], Notices: [] }
              : {
                  name: '导入测试',
                  title: '行者',
                  background: '来历',
                  style: '沉静',
                  greeting: '好久不见',
                  book: { Entries: [], Notices: [] },
                  system: '导入系统提示',
                  notes: '',
                  art: '',
                }
          break
        case 'export':
          value = true
          break
        case 'chat':
          if (window.holdReply) return
          if (window.failReply) {
            window.failReply = false
            return setTimeout(() => receive({ data: { id, error: '测试连接失败' } }), 15)
          }
          value = args.trial
            ? '（微笑）第' + ++replies + '次回复，客官请进。'
            : JSON.stringify({
                name: '云止',
                style: '语气温和',
                background: '在山间经营茶铺',
                greeting: '新茶煮好了。',
                loreName: '茶铺',
                loreKeys: '新茶',
                loreContent: '今日有茶。',
              })
          break
        case 'cancel':
          value = null
          break
        default:
          throw Error('Unexpected desktop request ' + type)
      }
      const data = structuredClone({ id, value })
      setTimeout(() => receive({ data }), 10)
    },
  }
}
const mockDesktop = (target) => target.addInitScript(initBridge, catalog)
await mockDesktop(page)

const loc = (s) => page.locator(s)
const btn = (name) => page.getByRole('button', { name, exact: true }).first()
const click = (name) => btn(name).click()
const input = (name) => page.getByLabel(name, { exact: true }).first()
const fill = (name, text) => input(name).fill(text)
const last = (type) => page.evaluate((type) => window.calls.filter((c) => c.type === type).at(-1)?.args, type)
const size = (width, height) => page.setViewportSize({ width, height })
const screen = async (name) => {
  await page.evaluate(async () => {
    await document.fonts.ready
    await Promise.all([...document.images].filter((i) => i.loading !== 'lazy').map((i) => i.decode()))
    await Promise.all(
      document
        .getAnimations()
        .filter((a) => a.effect.getTiming().iterations === 1)
        .map((a) => a.finished.catch(() => {})),
    )
  })
  assert.equal(await loc('vite-error-overlay').count(), 0)
  assert.equal(await loc('body').evaluate((el) => el.scrollWidth <= innerWidth), true)
  if (out) await page.screenshot({ path: join(out, name + '.png') })
}
const home = () => page.keyboard.press('Escape')
try {
  await page.goto('https://lingshu.local/index.html')
  await loc('.hero').waitFor()
  assert.equal(await page.title(), '灵枢 · 不问凡尘')
  await screen('home')

  assert.ok(!(await loc('.navbar').innerText()).includes('LM Studio'))
  for (const p of art.people) {
    await click('选择' + p.name)
    assert.equal(await loc('.intro h1').textContent(), p.name)
    assert.equal(
      await loc('.heroArt').getAttribute('src'),
      './figures/' + art.figures[p.portrait.split('/').pop()],
    )
  }
  await click('选择苏倾盏')
  await fill('快捷试聊', '河望镇有哪家客栈？')
  await click('选择陆浩元')
  assert.equal(await input('快捷试聊').inputValue(), '')
  await click('选择苏倾盏')
  assert.ok((await input('快捷试聊').inputValue()).includes('河望镇'))
  await input('快捷试聊').press('Enter')
  await btn('重新生成').waitFor()
  assert.equal((await last('chat')).messages.at(-1).content, '河望镇有哪家客栈？')
  await click('重新生成')
  await click('并排对比回复')
  assert.equal(await loc('.abCard').count(), 2)
  await screen('compare')
  await click('用这一句')
  await click('收藏回复')
  await click('收入对话示例')
  await click('对话与记忆')
  assert.match(await input('对话示例').inputValue(), /第1次回复/)
  await fill('私人记忆', '不会随卡导出')
  await click('专注写作')
  assert.equal(await loc('.compose').isVisible(), false)
  await click('边改边聊')
  await click('性格微调')
  const compass = await loc('.compassSvg').boundingBox()
  await page.mouse.click(compass.x + compass.width * 0.7, compass.y + compass.height * 0.3)
  const point = await loc('.compassCol small').innerText()
  await input('烟火气与仙气').fill('94')
  await click('+ 清冷自持')
  await screen('tone')
  await click('把这份语气写入性格设定')
  await loc('.savedTag').filter({ hasText: '已自动保存' }).waitFor()
  await page.reload()
  await click('编辑人物')
  assert.match(await input('性格与说话方式').inputValue(), /清雅出尘.*清冷自持/)
  await click('性格微调')
  assert.equal(await input('烟火气与仙气').inputValue(), '94')
  assert.equal(await loc('.compassCol small').innerText(), point)
  assert.equal(await loc('.traitPill.on').count(), 1)
  await click('把这份语气写入性格设定')
  assert.equal((await input('性格与说话方式').inputValue()).split('语气倾向').length, 2)
  await click('版本')
  await page.getByPlaceholder(/给这个版本/).fill('回退测试')
  await click('保存当前版本')
  await click('关闭')
  await fill('人物背景', '更改背景')
  await click('更换立绘')
  assert.equal(await loc('[type=file]').isVisible(), false)
  await screen('picker')
  await click('浏览游戏全部立绘')
  await fill('搜索游戏人物', '李清月')
  await loc('dialog .npcs button').first().click()
  await loc('.painting img[src*="190102"]').waitFor()
  await loc('input[type=file]').setInputFiles(join(web, 'portraits/145.png'))
  await loc('.painting.custom').waitFor()
  await click('关闭')
  await click('版本')
  await loc('dialog .option').first().click()
  await click('恢复此版')
  await loc('.painting img[src*="100000"]').waitFor()
  assert.equal(await input('人物背景').inputValue(), art.people[0].background)
  await click('性格微调')
  assert.equal(await input('烟火气与仙气').inputValue(), '94')
  await click('基础设定')
  await click('角色卡')
  await click('导出文本卡 (JSON)')
  assert.equal((await last('export')).data.data.name, '苏倾盏')
  assert.ok(!JSON.stringify(await last('export')).includes('不会随卡导出'))
  await click('导出图片卡 (PNG)')
  await page.waitForFunction(() => window.calls.some((c) => c.type === 'export' && c.args.png?.length > 5000))
  await click('关闭')
  await click('历史试聊记录')
  assert.match(await loc('dialog .excerpt').innerText(), /第1次回复/)
  await click('保存当前对话，另起一段')
  assert.equal(await loc('.message').count(), 1)
  await click('历史试聊记录')
  await loc('dialog .option').first().click()
  await click('按这句改人设')
  await fill('你想怎么调整？', '让语气柔和')
  await click('生成建议')
  await btn('采用并重说一句').waitFor()
  for (const row of await loc('dialog .diff').all()) {
    if (!(await row.innerText()).includes('性格与话风')) await row.locator('input').uncheck()
  }
  await click('采用并重说一句')
  await loc('.bubble').filter({ hasText: '第1次回复' }).waitFor()
  assert.equal(await loc('.paintingName h1').innerText(), '苏倾盏')
  assert.equal(await input('性格与说话方式').inputValue(), '语气温和')
  await click('纯试聊')
  await page.evaluate(() => (window.failReply = true))
  await fill('输入消息', '再来一杯。')
  await click('发送')
  await btn('检查模型').waitFor()
  await click('发送')
  await loc('.bubble').filter({ hasText: '第2次回复' }).waitFor()
  assert.equal(await loc('.me .bubble').count(), 2)
  await page.evaluate(() => (window.holdReply = true))
  await fill('输入消息', '先等等')
  await click('发送')
  await click('停止生成')
  assert.ok((await last('cancel')).token)
  await page.evaluate(() => (window.holdReply = false))
  await home()
  console.log('OK roster, quick chat, compare, tone, versions, PNG, JSON, history, rewrite, retry, cancel')

  await page.reload()
  await loc('.hero').waitFor()

  await click('偏好设置')
  await fill('试聊中的称呼', '小舟')
  await page.getByText('试聊朗读与本机联动').click()
  await input('朗读方式').selectOption('external')
  await click('发送测试句')
  assert.equal((await last('speak')).name, '苏倾盏')
  await input('朗读方式').selectOption('')
  await page.locator('summary').filter({ hasText: '工具插件' }).click()
  await click('导入插件清单')
  await click('启用')
  await btn('停用').waitFor()
  await click('关闭')
  await click('编辑人物')
  await click('让 AI 帮我改写')
  await page.getByText('使用文字插件').click()
  await click('发送给测试插件')
  await click('采用处理结果')
  assert.match(await input('人物背景').inputValue(), /插件改写/)
  await fill('输入消息', '松林茶棚')
  await click('发送')
  await page.waitForFunction(
    () =>
      !document.querySelector('.chat .spin') && document.querySelector('.log').innerText.includes('客官请进'),
  )
  await home()
  await click('世界书')
  await click('新增条目')
  await fill('条目名称', '旧友')
  await fill('触发关键词', '松林，茶棚')
  await fill('背景内容', '故人小聚')
  await page.getByText('更多触发条件与顺序').click()
  await input('检索范围').selectOption('recent-users')
  await fill('系统提示需包含', '小舟')
  await fill('附加关键词', 'Tea')
  await page.getByLabel('区分大小写').check()
  await fill('试触发', 'tea')
  assert.equal(await loc('.wbHitCard').count(), 0)
  await fill('试触发', 'Tea tea')
  await loc('.wbHitCard').waitFor()
  assert.deepEqual(await loc('.wbHighlight mark').allTextContents(), ['Tea'])
  await loc('.wbHitCard').scrollIntoViewIfNeeded()
  await screen('world')
  await click('导出')
  assert.equal((await last('export')).entries[0].Scope, 'recent-users')
  await click('导入')
  await page.locator('.notice').filter({ hasText: '没有可导入' }).waitFor()
  await click('提示词')
  const firstName = await input('模块名称').inputValue()
  await click('下移')
  assert.equal(await input('模块名称').inputValue(), firstName)
  await click('上移')
  await click('添加提示块')
  await fill('模块名称', '末段')
  await fill('提示词内容', '月下与故人相逢')
  await input('提示词内容').evaluate((el) => el.setSelectionRange(3, 5))
  await page.getByTitle('插入 {{char}}', { exact: true }).click()
  assert.equal(await input('提示词内容').inputValue(), '月下与{{char}}相逢')
  assert.equal(await input('提示词内容').evaluate((el) => el.selectionStart), 11)
  await click('上移')
  await fill('模拟下一句话', ' Tea tea ')
  const parts = await loc('.previewSeg pre').allTextContents()
  assert.ok(parts.includes('月下与苏倾盏相逢') && parts.some((p) => p.includes('故人小聚')))
  assert.match(await loc('.ctxLegend').innerText(), /世界书/)
  await screen('prompts')
  await click('首页')
  await fill('快捷试聊', 'Tea tea')
  await click('发送')
  await page.waitForFunction(() => window.calls.at(-1).type === 'chat')
  const rendered = (await last('chat')).messages
  assert.equal(parts.join('\n\n'), rendered.map((m) => m.content).join('\n\n'))
  await home()
  await click('提示词')
  for (const b of await loc('.listRow').all()) {
    await b.click()
    await page.getByLabel('试聊启用').uncheck()
  }
  assert.equal(await loc('.thirds section:last-child pre').first().textContent(), art.people[0].greeting)
  await click('游戏全局模板')
  await fill('模板内容', '模板一')
  await click('写入 1 项')
  await page.getByText('已更新游戏全局提示词').waitFor()
  assert.equal((await last('apply')).changes[0].value, '模板一')
  await click('关闭')
  console.log('OK TTS, plugins, 5-turn lore, case-sensitive highlights, preview vs payload, global templates')

  await page.reload()
  await loc('.hero').waitFor()

  await click('模型')
  await click('Ollama（本机）')
  assert.equal(await input('方案名称').inputValue(), 'Ollama（本机）')
  assert.equal(await page.getByPlaceholder(/留空时试聊/).inputValue(), '')
  assert.match(await input('服务地址（兼容 OpenAI 接口）').inputValue(), /11434/)
  assert.equal(await loc('[type=password]').inputValue(), '')
  await click('获取模型')
  await input('选择发现的模型').selectOption('test-b')
  await click('发送测试')
  await loc('.success').filter({ hasText: '测试连接成功' }).waitFor()
  await fill('回复等待（秒）', '29')
  await click('保存并启用')
  await loc('.error').filter({ hasText: '30 到 1800' }).waitFor()
  await fill('回复等待（秒）', '432')
  await click('保存并启用')
  await loc('.listRow.active').filter({ hasText: 'Ollama' }).waitFor()
  assert.equal(await loc('.listRow').count(), 2)
  const save = await last('save')
  assert.notEqual(save.profile.Id, 'local')
  assert.equal(save.profile.Model, 'test-b')
  assert.equal(save.profile.WaitSeconds, 432)
  await screen('models')
  await click('首页')
  await click('编辑人物')
  await input('切换试聊模型').selectOption('local')
  await page.waitForFunction(() => document.querySelector('.modelPicker').value === 'local')
  await home()
  await click('模型')
  assert.equal(await input('回复等待（秒）').inputValue(), '300')
  assert.equal(await page.getByPlaceholder(/留空时试聊/).inputValue(), 'local-test')
  await loc('.listRow').filter({ hasText: 'Ollama' }).click()
  await click('移除')
  await page.waitForFunction(() => document.querySelectorAll('.listRow').length === 1)
  await click('游戏联动')
  await btn('刷新状态').waitFor()
  if (await btn('停用补丁').isVisible()) await click('停用补丁')
  await btn('启用补丁').waitFor()
  assert.equal(await btn('启用补丁').isEnabled(), true)
  await page.evaluate(() => (window.statusFixture.located = false))
  await click('刷新状态')
  await page.getByText('请选择游戏目录', { exact: false }).waitFor()
  assert.equal(await btn('启用补丁').isDisabled(), true)
  await page.evaluate(() => (window.statusFixture.located = true))
  await click('刷新状态')
  await page.getByText('已定位游戏目录', { exact: false }).waitFor()
  assert.equal(await btn('启用补丁').isEnabled(), true)
  assert.doesNotMatch(await loc('.room').innerText(), /LM Studio|Ollama|已同步|\d+ 秒/)
  await screen('game')
  await page.evaluate(() => Object.assign(window.statusFixture, { enabled: true, waitSynced: false }))
  await click('刷新状态')
  await btn('同步补丁').waitFor()
  assert.match(await loc('.topoCard').innerText(), /尚未同步/)
  await click('同步补丁')
  await page.getByText('已同步到游戏补丁').waitFor()
  assert.equal(Object.hasOwn(await last('apply'), 'seconds'), false)
  await click('复制地址')
  assert.equal(await page.evaluate(() => window.copied), 'http://127.0.0.1:18181/v1')
  await click('启动代理')
  await click('关闭代理')
  await btn('启动代理').waitFor()
  await click('预览并写入游戏')
  await click('更换目标人物')
  await fill('搜索游戏人物', '陆浩元')
  await loc('dialog .npcs button').first().click()
  await click('仅绑定，暂不写入')
  await page.getByText('游戏编号 190012', { exact: true }).waitFor()
  await click('预览并写入游戏')
  await click('写入所选 2 项')
  await btn('完成').waitFor()
  assert.ok((await last('apply')).changes.every((c) => c.key.startsWith('190012/')))
  await click('完成')
  await click('从游戏读取人物进行改写')
  await fill('搜索游戏人物', '李清月')
  await loc('dialog .npcs button').first().click()
  await btn('游戏字段').waitFor()
  assert.equal(await input('人物背景').inputValue(), '游戏背景')
  assert.equal(await input('开场白').inputValue(), art.people[2].greeting)
  await click('游戏字段')
  await fill('隐藏设定', '已改写')
  await click('应用到游戏')
  await loc('dialog').getByRole('checkbox', { name: '隐藏设定' }).check()
  await click('写入所选 1 项')
  await btn('完成').waitFor()
  assert.equal((await last('apply')).changes[0].value, '已改写')
  await click('完成')
  await home()
  await loc('.newRole').click()
  await page.getByText('导入角色卡').click()
  await loc('.paintingName h1').filter({ hasText: '导入测试' }).waitFor()
  await click('查看试聊上下文')
  assert.doesNotMatch(await loc('dialog').innerText(), /导入系统提示/)
  await click('关闭')
  await home()
  await click('世界书')
  await page.evaluate(() => {
    window.importEntries = [
      {
        Id: 'lore-1',
        Name: '石桥',
        Content: '通往城南',
        Keywords: '桥',
        Enabled: true,
        Always: false,
        Priority: 10,
        Scope: 'last-user',
        Secondary: '',
        Logic: 0,
        MatchAll: false,
        CaseSensitive: false,
        SystemMatch: '',
      },
    ]
  })
  await click('导入')
  await fill('试触发', '桥在何处？')
  await loc('.wbHitCard').filter({ hasText: '石桥' }).waitFor()
  await click('删除条目并存档')
  assert.equal(await loc('.wbHitCard').count(), 0)
  await home()
  await click('编辑人物')
  await click('版本')
  await loc('dialog .option').first().click()
  await click('恢复此版')
  await click('世界书')
  assert.equal(await input('世界书条目').inputValue(), 'lore-1')
  assert.equal(await input('条目名称').inputValue(), '石桥')
  await home()
  await loc('.newRole').click()
  await click('一句话造人')
  await fill('描述你想创建的人物', '开茶铺的故人')
  await click('生成建议')
  await click('采用所选')
  await loc('.paintingName h1').filter({ hasText: '云止' }).waitFor()
  await loc('.moonGate.scenery').waitFor()
  await click('更换立绘')
  await loc('input[type=file]').setInputFiles(join(web, 'portraits/145.png'))
  await click('移除自选图片')
  await loc('.moonGate.scenery').waitFor()
  await click('关闭')
  await home()
  await click('人物')
  await loc('.galleryItem').first().hover()
  await click('收藏人物')
  await click('收藏')
  assert.equal(await loc('.galleryItem').count(), 1)
  await click('归档人物')
  await click('归档')
  await click('移回人物列表')
  await click('全部')
  await page.getByPlaceholder(/搜索姓名或身份/).fill('云止')
  assert.equal(await loc('.galleryItem').count(), 1)
  await loc('.galleryItem .cardArt').first().click()
  await home()
  await size(900, 680)
  await click('开始试聊')
  await loc('.compose').waitFor()
  await screen('narrow')
  await click('专注写作')
  await loc('.writing').waitFor()
  await click('边改边聊')
  await click('试聊')
  await loc('.compose').waitFor()
  await click('写设定')
  await loc('.writing').waitFor()
  await home()
  await fill('快捷试聊', '茶可煮好了？')
  await input('快捷试聊').press('Enter')
  await btn('重新生成').waitFor()
  await home()
  await size(1240, 720)
  await click('编辑人物')
  await screen('small')
  await home()
  await loc('.newRole').click()
  await fill('人物姓名', '无名客')
  await click('从空白开始')
  await fill('性格与说话方式', '语气倾向：不愿谈论身世。')
  await click('性格微调')
  assert.equal(await loc('.traitPill.on').count(), 0)
  await click('把这份语气写入性格设定')
  assert.match(await input('性格与说话方式').inputValue(), /\n语气倾向：不愿谈论身世。$/)
  await home()
  await page.evaluate(() => (window.failStatus = true))
  await click('游戏联动')
  await page.getByText('测试目录暂不可用').waitFor()
  await click('刷新状态')
  await btn('停用补丁').waitFor()
  console.log(
    'OK presets, switching, patch state, proxy, binding, game fields, imports, authoring, archive, modes',
  )

  // Fresh, independent WebView profile. Simulate a Workshop user who locates the game later.
  const firstRun = await browser.newPage()
  firstRun.setDefaultTimeout(4500)
  firstRun.on('pageerror', (e) => errors.push(e.message))
  firstRun.on('console', (m) => {
    if (m.type() === 'error') errors.push(m.text())
  })
  await firstRun.route('**/*', serve)
  await mockDesktop(firstRun)
  const dynamic = 'game-100000.png'
  const alternate = { ...art.avatars, 'portrait/test.png': dynamic }
  const figures = { ...art.figures, [dynamic]: art.figures[art.people[0].portrait.split('/').pop()] }
  let missing = false
  await firstRun.route('https://lingshu.local/portraits/' + dynamic, (route) =>
    missing ? route.fulfill({ status: 404 }) : route.fulfill({ path: join(web, art.people[0].portrait) }),
  )
  let located = false
  await firstRun.route('https://lingshu.local/library.json', (route) =>
    route.fulfill({
      json: located
        ? { ...art, localArt: true, avatars: missing ? art.avatars : alternate, figures: missing ? art.figures : figures }
        : {
            ...art,
            avatars: alternate,
            localArt: false,
            figures: {},
            intros: {},
            people: art.people.map((p, i) => ({ ...p, greeting: '', portrait: i ? p.portrait : './portraits/' + dynamic })),
          },
    }),
  )
  await firstRun.goto('https://lingshu.local/index.html')
  await firstRun.locator('.heroArt.head').waitFor()
  const firstClick = (name) => firstRun.getByRole('button', { name, exact: true }).first().click()
  await firstClick('编辑人物')
  const opening = firstRun.getByLabel('开场白', { exact: true })
  assert.equal(await opening.inputValue(), '')
  await opening.fill('玩家写下的开场白')
  await firstRun.locator('.savedTag').filter({ hasText: '已自动保存' }).waitFor()
  located = true
  await firstRun.reload()
  await firstRun.locator('.heroArt.figure').waitFor()
  await firstClick('编辑人物')
  assert.equal(await opening.inputValue(), '玩家写下的开场白')
  await firstClick('返回首页')
  missing = true
  await firstRun.reload()
  await firstRun.locator('.thumbs button[aria-label="选择苏倾盏"] b').waitFor()
  assert.equal(await firstRun.locator('.heroArt').count(), 0)
  await firstClick('编辑人物')
  await firstClick('角色卡')
  await firstClick('导出图片卡 (PNG)')
  await firstRun.waitForFunction(() => window.calls.some((c) => c.type === 'export' && c.args.png?.length > 5000))
  missing = false
  await firstRun.reload()
  await firstRun.locator('.heroArt.figure').waitFor()
  console.log('OK missing game portrait, PNG fallback, recover original artwork on reconnect')
  await firstClick('选择陆浩元')
  await firstClick('编辑人物')
  assert.ok(art.people[1].greeting)
  assert.equal(await opening.inputValue(), art.people[1].greeting)
  await firstRun.close()
  console.log('OK portrait fallback, restore untouched openings, preserve authored opening')
  assert.deepEqual(errors, [])
  console.log('PASS · no page or console errors')
} catch (error) {
  console.error(error.stack, errors)
  console.error((await loc('body').innerText()).slice(-430))
  if (out) await page.screenshot({ path: join(out, 'failure.png') })
  process.exitCode = 1
} finally {
  await browser.close()
}
