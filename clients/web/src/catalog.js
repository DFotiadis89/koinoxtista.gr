// The controls below know only field metadata and row IDs.
const node = (tag, text) => {
  const el = document.createElement(tag)
  if (text !== undefined) el.textContent = text
  return el
}

export function mountCatalog(root, url, api, run) {
  const section = node('details')
  section.className = 'catalog'
  section.append(node('summary', 'Προσαρμοσμένοι πίνακες'))
  const panel = node('article')
  section.append(panel)
  root.append(section)

  async function render(selected) {
    const data = await api(url)
    if (!section.isConnected) return
    const { spec, rows } = data
    const tabs = node('select')
    tabs.setAttribute('aria-label', 'Πίνακας')
    for (const t of spec.tables) tabs.add(new Option(t.label, t.key))
    if (selected) tabs.value = selected
    function draw() {
      const t = spec.tables.find(x => x.key === tabs.value)
      const form = node('form')
      const table = node('table')
      const head = table.createTHead().insertRow()
      const body = table.createTBody()
      const inputs = new Map()
      const names = new Map()
      for (const field of t.fields) {
        head.append(node('th', field.label))
        const label = node('label', field.label + (field.required ? ' *' : ''))
        const control = node(field.kind === 'reference' ? 'select' : 'input')
        if (field.kind === 'reference') {
          const target = spec.tables.find(x => x.key === field.target)
          control.add(new Option('Επιλογή · ' + target.label, ''))
          for (const row of rows.filter(r => r.table === target.key)) {
            const title = row.values[target.fields[0].key]
            names.set(row.id, title)
            control.add(new Option(title, row.id))
          }
          if (control.options.length === 1 && field.required)
            label.append(node('p', 'Προσθέστε πρώτα εγγραφή στον πίνακα «' + target.label + '».'))
        } else {
          control.type = { integer: 'number', text: 'text', date: 'date' }[field.kind]
          if (field.kind === 'text') control.maxLength = 100
          if (field.kind === 'integer') control.step = '1'
        }
        control.required = field.required
        inputs.set(field.key, control)
        label.append(control)
        form.append(label)
      }
      const submit = node('button', 'Προσθήκη')
      form.append(submit)
      for (const record of rows.filter(r => r.table === t.key)) {
        const tr = body.insertRow()
        for (const field of t.fields) {
          const v = Object.hasOwn(record.values, field.key) ? record.values[field.key] : ''
          tr.insertCell().textContent = field.kind === 'reference' ? names.get(v) ?? '—' : v || '—'
        }
      }
      form.addEventListener('submit', event => {
        event.preventDefault()
        event.stopPropagation()
        run(async () => {
          const values = Object.fromEntries([...inputs].map(([key, el]) => [key, el.value]))
          await api(url + '/' + t.key, { version: spec.version, values })
          form.reset()
          await render(t.key)
        })
      })
      const scroll = node('div')
      scroll.className = 'records'
      scroll.append(table)
      panel.replaceChildren(tabs, form, body.rows.length ? scroll : node('p', 'Καμία εγγραφή ακόμη.'))
    }
    tabs.onchange = draw
    draw()
  }
  section.ontoggle = () => {
    if (section.open) run(() => render())
  }
}
