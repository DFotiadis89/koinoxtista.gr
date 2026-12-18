import test from 'node:test'
import assert from 'node:assert/strict'
import { overview } from '../src/overview.js'

const at = '2026-12-18T10:00:00Z'
const entry = description => ({unit:'a', description, at, cents:1200})
const proposal = (id, choice) => ({
  id, title:'Πρόταση ' + id, closed:false, eligible:[{unit:'a', choice}],
  yes:3, no:1, needed:5, quorumPercent:50
})
const render = fields => overview({admin:false, entries:[], proposals:[], activity:[], ...fields}, {
  unitName:() => 'Α1', money:cents => String(cents), labels:{payment:'Πληρωμή'},
  esc:value => String(value).replaceAll('<','&lt;').replaceAll('>','&gt;')
})

test('member sees recent scoped entries and ballot status, including a no vote', () => {
  const entries = [entry('Παλιά'), entry('Ρεύμα'), entry('<νερό>')]
  const html = render({entries, proposals:[proposal('p1', false), proposal('p2', null)],
    activity:[{action:'payment', at}]})
  assert.match(html, /&lt;νερό&gt;[\s\S]*Ρεύμα/)
  assert.equal(entries[0].description, 'Παλιά')
  assert.match(html, /#poll-p1[\s\S]*Α1 · Ψηφίσατε/)
  assert.match(html, /#poll-p2[\s\S]*Εκκρεμεί η ψήφος σας/)
  assert.doesNotMatch(html, /Παλιά|<νερό>|#activity|Πληρωμή|Όριο απαρτίας/)
})

test('owner sees supplied counts and recent actions without personal ballot or actor details', () => {
  const html = render({admin:true, proposals:[proposal('a', true)],
    activity:[{action:'payment', at, actor:'private-id'}]})
  assert.match(html, /Ναι 3 · Όχι 1 · Όριο απαρτίας 5 \(50%\)/)
  assert.match(html, /#activity[\s\S]*Πληρωμή/)
  assert.doesNotMatch(html, /private-id|Ψηφίσατε/)
})

test('a different community with the same unit label shares no entries or proposals', () => {
  const first = render({entries:[entry('Θέρμανση')], proposals:[proposal('first', true)]})
  const second = render({entries:[entry('Ασανσέρ')], proposals:[{...proposal('closed', null), closed:true}]})
  assert.match(first, /Θέρμανση[\s\S]*#poll-first/)
  assert.match(second, /Ασανσέρ[\s\S]*Α1/)
  assert.doesNotMatch(second, /Θέρμανση|#poll-|Ψηφίσατε/)
  assert.match(second, /Δεν υπάρχουν ανοιχτές ψηφοφορίες/)
  assert.match(render({}), /Δεν υπάρχουν κινήσεις/)
})
