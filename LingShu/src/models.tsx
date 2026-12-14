import { useState } from 'react'
import { Check, LoaderCircle, Plus, Radio, Trash2 } from 'lucide-react'
import { call, failText } from './bridge'
import { type Models, type Profile, model as blank } from './data'
import { Field, Header, Panel, useStudio } from './ui'

const PRESETS = [
  { name: 'LM Studio（本机）', address: 'http://127.0.0.1:1234/v1', wait: 300 },
  { name: 'Ollama（本机）', address: 'http://127.0.0.1:11434/v1', wait: 300 },
  { name: 'DeepSeek', address: 'https://api.deepseek.com/v1', wait: 120 },
  { name: 'OpenAI', address: 'https://api.openai.com/v1', wait: 120 },
]

export function ModelSettings({ dialog = false }: { dialog?: boolean }) {
  const { model, models, setModels, close, toast } = useStudio()
  const [draft, edit] = useState(model),
    [port, setPort] = useState(models.port),
    [key, setKey] = useState(''),
    [clear, reset] = useState(false)
  const [found, put] = useState<string[]>([]),
    [busy, wait] = useState(''),
    [note, say] = useState(''),
    [error, err] = useState('')
  const original = models.profiles.find((p) => p.Id === draft.Id)

  function pick(p: Profile) {
    edit(p)
    reset(false)
    setKey('')
    put([])
    err('')
    say('')
  }

  function patch(part: Partial<Profile>) {
    edit({ ...draft, ...part })
    say('')
    err('')
  }

  async function run(type: string) {
    if (
      type !== 'remove' &&
      (!Number.isInteger(draft.WaitSeconds) || draft.WaitSeconds < 30 || draft.WaitSeconds > 1800)
    ) {
      err('回复等待时间需为 30 到 1800 秒之间的整数。')
      return
    }
    wait(type)
    err('')
    say('')
    try {
      const data = {
        id: draft.Id,
        port,
        profile: {
          ...draft,
          Name: draft.Name.trim(),
          Address: draft.Address.trim(),
          Model: draft.Model.trim(),
        },
        clear,
        key,
        trust: draft.trust,
      }
      if (type === 'probe' || type === 'test') {
        const list = await call<string[]>(type, data)
        if (type === 'probe') {
          put(list)
          if (list.length && !list.includes(draft.Model)) patch({ Model: list[0] })
          say('发现 ' + list.length + ' 个可用模型')
        } else say('测试连接成功，已收到模型回复')
      } else {
        const next = await call<Models>(type, data)
        setModels(next)
        pick(next.profiles.find((p) => p.Id === next.active)!)
        if (dialog && type === 'save') close()
        toast(
          type === 'save' ? ['已保存并启用方案', next.waitNote].filter(Boolean).join(' · ') : '已移除方案',
        )
      }
    } catch (e) {
      err(failText(e))
    } finally {
      wait('')
    }
  }

  const newOne = () => pick({ ...blank(), Name: '新方案 ' + (models.profiles.length + 1), Address: '' })

  function fillPreset(preset: (typeof PRESETS)[number]) {
    const sameService = draft.Address.trim().replace(/\/+$/, '') === preset.address
    if (!original && sameService) return
    // A shortcut to another service must not overwrite a saved profile or reuse its model/key.
    const fresh = original ? blank() : draft
    pick({
      ...fresh,
      Name:
        original ||
        !draft.Name.trim() ||
        PRESETS.some((p) => p.name === draft.Name) ||
        /^新方案 \d+$/.test(draft.Name)
          ? preset.name
          : draft.Name,
      Model: '',
      Address: preset.address,
      WaitSeconds: preset.wait,
      trust: false,
      hasKey: false,
    })
  }
  const form = (
    <fieldset className="modelForm" disabled={!!busy}>
      <div className="presetBar">
        <small>{original ? '快捷新建方案' : '快捷填入'}</small>
        {PRESETS.map((p) => (
          <button key={p.name} type="button" className="presetBtn" onClick={() => fillPreset(p)}>
            {p.name}
          </button>
        ))}
      </div>

      <Field name="方案名称" value={draft.Name} change={(Name) => patch({ Name })} max={60} />
      <Field
        name="服务地址（兼容 OpenAI 接口）"
        value={draft.Address}
        change={(Address) => {
          patch({ Address, trust: false })
          put([])
          setKey('')
          reset(false)
        }}
        placeholder="http://127.0.0.1:1234/v1"
      />
      {/^http:\/\/(10\.|172\.(1[6-9]|2\d|3[01])\.|192\.168\.)/.test(draft.Address) && (
        <label className="check">
          <input type="checkbox" checked={!!draft.trust} onChange={() => patch({ trust: !draft.trust })} />
          允许向此局域网地址明文发送请求
        </label>
      )}
      <label className="field">
        <span className="fieldHead">
          <span className="fieldTitle">API 密钥</span>
          <small className="fieldNote">按当前 Windows 账户加密保存</small>
        </span>
        <input
          type="password"
          autoComplete="off"
          value={key}
          onChange={(e) => setKey(e.target.value)}
          placeholder={
            original?.hasKey && original.Address === draft.Address && !clear
              ? '已加密保存，留空沿用'
              : '使用本机模型可留空'
          }
        />
      </label>
      {original?.hasKey && original.Address === draft.Address && !key && (
        <label className="check">
          <input type="checkbox" checked={clear} onChange={() => reset(!clear)} />
          清除已保存的密钥
        </label>
      )}
      <div className="row modelInput">
        <label className="field">
          <span className="fieldHead">
            <span className="fieldTitle">模型名称</span>
          </span>
          <input
            placeholder="留空时试聊使用 local-model"
            list="found"
            value={draft.Model}
            onChange={(e) => patch({ Model: e.target.value })}
          />
          <datalist id="found">
            {found.map((m) => (
              <option key={m} value={m} />
            ))}
          </datalist>
        </label>
        <button className="outline" disabled={!!busy} onClick={() => run('probe')}>
          获取模型
        </button>
      </div>
      {!!found.length && (
        <select
          aria-label="选择发现的模型"
          className="full"
          style={{ marginTop: 10 }}
          value={draft.Model}
          onChange={(e) => patch({ Model: e.target.value })}
        >
          {found.map((m) => (
            <option key={m} value={m}>
              {m}
            </option>
          ))}
        </select>
      )}
      <div className="params">
        {(
          [
            ['WaitSeconds', '回复等待（秒）', 30, 1800, 1],
            ['Temperature', '自由度（温度）', 0, 2, 0.1],
            ['TopP', 'Top P', 0, 1, 0.05],
            ['MaxTokens', '单次输出上限', 1, 1000000, 1],
          ] as const
        ).map(([k, label, min, max, step]) => (
          <label
            className="field"
            key={k}
            title={k === 'WaitSeconds' ? '用于试聊和代理，并自动同步到已启用的游戏补丁' : undefined}
          >
            <span className="fieldHead">
              <span className="fieldTitle">{label}</span>
            </span>
            <input
              type="number"
              min={min}
              max={max}
              step={step}
              placeholder="默认"
              value={k === 'WaitSeconds' && !draft[k] ? '' : (draft[k] ?? '')}
              onChange={(e) =>
                patch({ [k]: e.target.value === '' && k !== 'WaitSeconds' ? null : +e.target.value })
              }
            />
          </label>
        ))}
      </div>
      <details>
        <summary>本机代理端口设置</summary>
        <input aria-label="代理端口" type="number" value={port} onChange={(e) => setPort(+e.target.value)} />
      </details>
      {(error || models.error) && <p className="error">{error || models.error}</p>}
      {note && <p className="success">{note}</p>}
      <div className="row wrap sticky">
        {original && draft.Id !== models.active && (
          <button disabled={!!busy} onClick={() => run('remove')}>
            <Trash2 />
            移除
          </button>
        )}
        <span className="grow" />
        {busy && <LoaderCircle className="spin" />}
        <button className="outline" disabled={!!busy} onClick={() => run('test')}>
          <Radio />
          发送测试
        </button>
        <button className="primary" disabled={!!busy} onClick={() => run('save')}>
          保存并启用
        </button>
      </div>
    </fieldset>
  )

  if (dialog)
    return (
      <Panel title="切换或管理模型方案" wide>
        <div className="row">
          <select
            aria-label="供应商"
            value={original?.Id || ''}
            disabled={!!busy}
            onChange={(e) => pick(models.profiles.find((p) => p.Id === e.target.value)!)}
          >
            {!original && <option value="">新方案</option>}
            {models.profiles.map((p) => (
              <option key={p.Id} value={p.Id}>
                {p.Name}
              </option>
            ))}
          </select>
          <button className="outline" disabled={!!busy} onClick={newOne}>
            <Plus />
            新方案
          </button>
        </div>
        {form}
      </Panel>
    )

  return (
    <main className="room">
      <Header title="模型供应商" sub="管理本地或云端 AI 模型，回复等待时间会自动同步给游戏补丁">
        <button className="primary" disabled={!!busy} onClick={newOne}>
          <Plus />
          添加方案
        </button>
      </Header>
      <div className="split">
        <section className="list scroll">
          {models.profiles.map((p) => (
            <button
              className={'listRow' + (p.Id === draft.Id ? ' active' : '')}
              key={p.Id}
              disabled={!!busy}
              onClick={() => pick(p)}
            >
              {p.Id === model.Id && <Check style={{ color: 'var(--jade-hi)' }} />}
              <span>{p.Name}</span>
              <small>{p.Model || p.Address || '未填地址'}</small>
            </button>
          ))}
        </section>
        <section className="paper scroll">{form}</section>
      </div>
    </main>
  )
}
