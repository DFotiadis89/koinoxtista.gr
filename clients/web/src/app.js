import { mountCatalog } from './catalog.js'
import { overview } from './overview.js'
const $ = id => document.getElementById(id)
const base = '/api/communities/'
const empty = '00000000-0000-0000-0000-000000000000'
const eur = new Intl.NumberFormat('el-GR',{style:'currency',currency:'EUR'})
const money = cents => eur.format(cents / 100)
const esc = s => String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
let active = '', busy = false
async function api(url, data) {
  const res = await fetch(url, data ? {
    method:'POST',headers:{'Content-Type':'application/json','X-Koinoxtista':'1'},body:JSON.stringify(data)
  } : {})
  if(res.status === 401){
    reset()
    if(url === base) return null
    throw Error('Ελέγξτε τα στοιχεία σύνδεσης.')
  }
  if(!res.ok){
    const reason = await res.json().catch(()=>({}))
    throw Error(reason.detail || (res.status===429?'Δοκιμάστε ξανά σε ένα λεπτό.':'Η ενέργεια απέτυχε.'))
  }
  return res.status === 204 ? null : res.json()
}
function reset(){
  active=''
  $('workspace').replaceChildren()
  $('groups').replaceChildren()
  $('desk').hidden=$('logout').hidden=$('invite').hidden=true
  $('code').value=''
  $('auth').hidden=false
  document.querySelectorAll('form').forEach(f=>f.reset())
}
async function run(fn){
  if(busy) return
  busy=true
  $('message').textContent=''
  try { await fn() }
  catch(e){ $('message').textContent=e.message; $('message').scrollIntoView() }
  finally { busy=false; $('groups').value=active }
}
async function load(id){
  const me=await api(base)
  if(!me)return
  $('auth').hidden=true
  $('desk').hidden=$('logout').hidden=false
  $('groups').replaceChildren(...me.groups.map(g=>new Option(g.name,g.id)))
  $('setup').open=!me.groups.length
  await show(id || me.groups[0]?.id || '')
}
async function show(id){
  if(id!==active){ $('code').value=''; $('invite').hidden=true }
  active=id
  $('workspace').replaceChildren()
  if(!id)return
  const g=await api(base+id)
  const mine=g.units.filter(u=>u.mine)
  const options=units=>units.map(u=>`<option value="${u.id}">${esc(u.name)}</option>`).join('')
  const unitName=id=>esc(g.units.find(u=>u.id===id)?.name ?? 'Κοινότητα')
  const amount=lines=>money(lines.reduce((sum,e)=>sum+e.cents,0))
  const name='<label>Περιγραφή<input name="name" maxlength="100" required></label>'
  const total='<label>Ποσό (€)<input name="amount" inputmode="decimal" required></label>'
  const select=`<label>Ιδιοκτησία<select name="unit" required>${options(g.units)}</select></label>`
  const act=(task,text,attrs='')=>`<button data-action="${task}" ${attrs}>${text}</button>`
  const polls=g.proposals.map(p=>`<div class="poll" id="poll-${esc(p.id)}">
    <small>${unitName(p.source)} → ${p.source?'Κοινότητα':'Ιδιοκτησίες'}</small>
    <h3>${esc(p.title)}</h3><b>${p.outcome}</b>
    <p>Ναι ${p.yes} · Όχι ${p.no} · Απαρτία ${p.needed} ιδιοκτησίες (${p.quorumPercent}%)</p>
    ${p.closed?'':p.eligible.map(u=>`<div class="row"><span>${unitName(u.unit)}</span>
      ${[true,false].map(v=>act('vote',v?'Ναι':'Όχι',`data-proposal="${p.id}" data-unit="${u.unit}" data-yes="${v}" aria-pressed="${v===u.choice}"`)).join('')}</div>`).join('')}
    ${!p.closed&&g.admin?act('close','Λήξη ψηφοφορίας',`data-proposal="${p.id}" class="light"`):''}
  </div>`).join('')
  const labels={unit:'Ιδιοκτησία',open:'Νέα πρόταση',close:'Λήξη',vote:'Ψήφος',create:'Δημιουργία',join:'Συμμετοχή',invite:'Πρόσκληση',expense:'Δαπάνη',payment:'Πληρωμή'}
  $('workspace').innerHTML=`
    <h1>${esc(g.name)}</h1>
    <div class="hero row"><span>${g.admin?'Συνολικό υπόλοιπο':'Υπόλοιπο ιδιοκτησιών μου'}</span><b>${amount(g.entries)}</b></div>
    ${overview(g, {esc, money, unitName, labels})}
    <div class="grid">
    <article><h2>Ιδιοκτησίες · ${g.units.reduce((n,u)=>n+u.shares,0)}/1000</h2>
    ${g.units.map(u=>`<div class="row"><span>${esc(u.name)}${u.mine?' • δική μου':''}<br>${u.shares}‰ · ${u.members} μέλη</span>
      ${g.admin||u.mine?amount(g.entries.filter(e=>e.unit===u.id)):''}
      ${g.admin?act('invite','Πρόσκληση',`data-unit="${u.id}" class="light"`):''}</div>`).join('')}
    ${g.admin?`<form data-task="unit"><label>Ιδιοκτησία<input name="name" required maxlength="100" placeholder="Α1"></label>
      <label>Χιλιοστά<input name="shares" type="number" min="1" max="1000" required></label><button>Προσθήκη</button></form>
      <p>Δημιουργήστε πρόσκληση για κάθε μέλος, ακόμη και για εσάς αν ψηφίζετε.</p>`:''}</article>
    <article id="assembly"><h2>Συνέλευση</h2>
    <p>Μία ψήφος ανά ιδιοκτησία με πλειοψηφία όσων ψήφισαν. Οι ισοψηφίες δεν μετρούν στην απαρτία.</p>
    <form data-task="open">${name}<label>Από<select name="unit" required>${g.admin?`<option value="${empty}">Κοινότητα</option>`:''}${options(mine)}</select></label>
    <label>Απαρτία (%)<input type="number" min="1" max="100" value="50" name="quorum" required></label>
    <button>Νέα πρόταση</button></form>${polls}</article>
    <article id="statement"><h2>Κινήσεις</h2><a href="${base+id}/ledger.ods">Εξαγωγή για LibreOffice (.ods)</a>
    ${g.admin?`<form data-task="expense">${name}${total}<button>Κατανομή δαπάνης</button></form>
    <form data-task="payment">${select}${name}${total}<button>Καταχώριση πληρωμής</button></form>`:''}
    ${g.entries.slice().reverse().map(e=>`<div class="row"><span>${unitName(e.unit)} · ${esc(e.description)}<br>${new Date(e.at).toLocaleDateString('el-GR')}</span><b>${money(e.cents)}</b></div>`).join('')}</article>
    ${g.admin?`<article id="activity"><h2>Πρόσφατη δραστηριότητα</h2>${g.activity.map(e=>`<div class="row">${labels[e.action]} <small>${new Date(e.at).toLocaleString('el-GR')}</small></div>`).join('')}</article>`:''}
    </div>`
  if(g.admin) mountCatalog($('workspace'),base+id+'/catalog',api,run)
}
$('groups').onchange=()=>run(()=>show($('groups').value))
$('logout').onclick=()=>run(async()=>{ await api('/api/logout',{}); reset() })
$('dismiss').onclick=()=>{ $('invite').hidden=true; $('code').value='' }
$('code').onclick=()=> $('code').select()
$('workspace').onclick=e=>{
  const b=e.target.closest('button[data-action]')
  if(!b)return
  run(async()=>{
    const input={...b.dataset}
    if(input.yes!==undefined)input.yes=input.yes==='true'
    if(input.action==='close'&&!confirm('Να κλείσει οριστικά η ψηφοφορία;'))return
    const reply=await api(base+active,input)
    if(reply.token){
      $('invite').hidden=false
      $('code').value=active+':'+reply.token
      $('code').select()
      $('invite').scrollIntoView()
    }
    await show(active)
  })
}
document.onsubmit=e=>{
  e.preventDefault()
  const form=e.target
  run(async()=>{
    const action=form.dataset.task
    const data=Object.fromEntries(new FormData(form))
    if(action==='auth'){
      if(e.submitter?.value==='register')await api('/api/register',data)
      await api('/api/login',data)
      form.reset()
      return load()
    }
    if(action==='create'||action==='join'){
      let url=base
      if(action==='join'){
        const [id,token]=data.name.trim().split(':')
        if(!/^[a-f0-9-]{36}$/i.test(id)||!token)throw Error('Ελέγξτε τον κωδικό πρόσκλησης.')
        url+=id+'/join'
        data.name=token
      }
      const result=await api(url,{action,...data})
      form.reset()
      return load(result.id)
    }
    if(data.shares)data.shares=Number(data.shares)
    if(data.quorum)data.quorum=Number(data.quorum)
    if(data.amount){
      if(!/^\d{1,9}([,.]\d{1,2})?$/.test(data.amount))throw Error('Παράδειγμα ποσού 24,50')
      data.cents=Math.round(Number(data.amount.replace(',','.'))*100)
      delete data.amount
      if(!form.dataset.request) form.dataset.request=crypto.randomUUID()
      data.request=form.dataset.request
    }
    await api(base+active,{action,...data})
    await show(active)
  })
}
run(()=>load())
