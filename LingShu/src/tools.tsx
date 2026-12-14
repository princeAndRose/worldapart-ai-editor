import { useEffect, useState } from 'react'
import { Plug, Square, Trash2, Volume2 } from 'lucide-react'
import { call } from './bridge'
import { labels, snapshot, type Desk, type Key, type Models } from './data'
import { Icon, useStudio } from './ui'

export function speak(desk: Desk, name: string, text: string) {
  return call('speak', { voice: desk.voice, port: desk.readerPort || 18993, name, text })
}
export function Tools() {
  const { desk, c, models, setModels, change, report } = useStudio()
  const [voices, put] = useState<string[]>([])
  const [waiting, busy] = useState(false)
  useEffect(() => {
    call<string[]>('voices')
      .then((v) => put(v || []))
      .catch(() => {})
  }, [])
  async function plugin(type: string, id?: string) {
    busy(true)
    try {
      setModels(await call<Models>(type, { id }))
    } catch (e) {
      report(e)
    } finally {
      busy(false)
    }
  }
  const external = desk.voice === 'external'
  return (
    <>
      <details className="tool">
        <summary>试聊朗读与本机联动</summary>
        <select
          className="full"
          aria-label="朗读方式"
          value={desk.voice || ''}
          onChange={(e) => change({ voice: e.target.value, auto: false })}
        >
          <option value="">关闭</option>
          {voices.map((v) => (
            <option key={v} value={v}>
              {v}
            </option>
          ))}
          <option value="external">本机 TTS 或其他 Mod</option>
        </select>
        {external && (
          <>
            <label className="field">
              <span>本机服务端口</span>
              <input
                type="number"
                min={1024}
                max={65535}
                value={desk.readerPort ?? 18993}
                onChange={(e) => change({ readerPort: +e.target.value, auto: false })}
              />
            </label>
            <p className="muted">由你启动兼容的本机工具。调用时只发送人物名和这条回复。</p>
            <pre>POST http://127.0.0.1:{desk.readerPort ?? 18993}/lingshu/v1/reply</pre>
          </>
        )}
        {desk.voice && (
          <>
            <label className="check">
              <input type="checkbox" checked={!!desk.auto} onChange={() => change({ auto: !desk.auto })} />
              {external ? '自动发送新试聊回复' : '自动朗读新回复'}
            </label>
            <div className="row">
              <button
                className="outline"
                onClick={() => speak(desk, c.name, '外头的江风生冷，客官进来寻个避风的座儿吧。').catch(report)}
              >
                <Volume2 />
                {external ? '发送测试句' : '试听'}
              </button>
              {!external && (
                <button onClick={() => call('speak').catch(report)}>
                  <Square />
                  停止
                </button>
              )}
            </div>
          </>
        )}
      </details>
      <details className="tool">
        <summary>工具插件　{models.plugins?.length || 0}</summary>
        {models.plugins?.map((p) => (
          <section key={p.Id} className="diff">
            <h3>{p.Name}</h3>
            <p className="muted">{p.info}</p>
            <div className="row">
              <button disabled={waiting} className="outline" onClick={() => plugin('pluginToggle', p.Id)}>
                {p.Enabled ? '停用' : '启用'}
              </button>
              <Icon title="移除插件" disabled={waiting} onClick={() => plugin('pluginRemove', p.Id)}>
                <Trash2 />
              </Icon>
            </div>
          </section>
        ))}
        <button disabled={waiting} className="outline" onClick={() => plugin('pluginImport')}>
          <Plug />
          导入插件清单
        </button>
      </details>
    </>
  )
}
export function ToolEdit() {
  const { c, models, update, report, close, toast } = useStudio()
  const [field, pick] = useState<Key>('background'),
    [text, show] = useState<string>(),
    [busy, wait] = useState(false)
  const enabled = models.plugins?.filter((p) => p.Enabled && p.Hooks.includes('edit-text')) || []
  if (!enabled.length) return null
  return (
    <details className="tool">
      <summary>使用文字插件</summary>
      <div className="row wrap">
        <select
          disabled={busy}
          value={field}
          onChange={(e) => {
            pick(e.target.value as Key)
            show(undefined)
          }}
        >
          {(Object.keys(labels) as Key[]).map((k) => (
            <option key={k} value={k}>
              {labels[k]}
            </option>
          ))}
        </select>
        {enabled.map((p) => (
          <button
            key={p.Id}
            disabled={busy}
            className="outline"
            onClick={async () => {
              wait(true)
              show(undefined)
              try {
                show(await call<string>('pluginEdit', { id: p.Id, text: c[field] }))
              } catch (e) {
                report(e)
              } finally {
                wait(false)
              }
            }}
          >
            发送给{p.Name}
          </button>
        ))}
      </div>
      {text !== undefined && (
        <>
          <p className="muted">{c[field]}</p>
          <pre>{text}</pre>
          <button
            className="primary"
            onClick={() => {
              update({ [field]: text, versions: snapshot(c, '插件改写前') })
              close()
              toast('已更新' + labels[field])
            }}
          >
            采用处理结果
          </button>
        </>
      )}
    </details>
  )
}
