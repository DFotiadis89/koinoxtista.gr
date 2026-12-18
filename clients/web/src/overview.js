const day = new Intl.DateTimeFormat('el-GR', {day:'numeric', month:'short', year:'numeric'})
const moment = new Intl.DateTimeFormat('el-GR', {day:'numeric', month:'short', hour:'2-digit', minute:'2-digit'})

// Use the same scoped response and escaped unit labels as the full statement.
export function overview(group, {esc, money, unitName, labels}) {
  const section = (target, title, rows, empty) => `
    <div class="summary-block">
      <h3><a href="#${target}">${title}</a></h3>
      ${rows.length ? `<ul>${rows.join('')}</ul>` : `<p>${empty}</p>`}
    </div>`

  const entries = group.entries.slice(-2).reverse().map(e => `
    <li><div>${esc(e.description)}<span>${unitName(e.unit)} · ${day.format(new Date(e.at))}</span></div>
      <b>${money(e.cents)}</b></li>`)

  const polls = group.proposals.filter(p => !p.closed).slice(0, 2).map(p => {
    const status = group.admin
      ? `Ναι ${esc(p.yes)} · Όχι ${esc(p.no)} · Όριο απαρτίας ${esc(p.needed)} (${esc(p.quorumPercent)}%)`
      : p.eligible.map(u => `${unitName(u.unit)} · ${u.choice == null ? 'Εκκρεμεί η ψήφος σας' : 'Ψηφίσατε'}`).join('<br>')
    return `<li><div><a href="#poll-${esc(p.id)}">${esc(p.title)}</a>
      <span>${status || 'Δεν έχετε ψήφο σε αυτή την πρόταση'}</span></div></li>`
  })

  const activity = group.admin ? group.activity.slice(0, 3).map(e => `
    <li>${esc(labels[e.action] ?? 'Ενέργεια')}<span>${moment.format(new Date(e.at))}</span></li>`) : []

  return `<section class="overview" aria-labelledby="overview-title">
    <h2 id="overview-title">Επισκόπηση <span>${group.admin ? 'Διαχείριση κοινότητας' : 'Μέλος'}</span></h2>
    <div class="summary-blocks">
      ${section('statement', 'Τελευταίες κινήσεις', entries, 'Δεν υπάρχουν κινήσεις.')}
      ${section('assembly', 'Ανοιχτές ψηφοφορίες', polls, 'Δεν υπάρχουν ανοιχτές ψηφοφορίες.')}
      ${group.admin ? section('activity', 'Δραστηριότητα', activity, 'Δεν υπάρχουν ενέργειες.') : ''}
    </div>
  </section>`
}
