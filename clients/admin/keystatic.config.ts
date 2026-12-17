import { config, singleton, fields } from '@keystatic/core'

const key = () => fields.text({ label: 'Κλειδί · π.χ. supplier_id', validation: { isRequired: true } })
const label = () => fields.text({ label: 'Τίτλος', validation: { isRequired: true } })

export default config({
  storage: { kind: 'local' },
  ui: { brand: { name: 'Κοινόχτιστα' } },
  singletons: {
    catalog: singleton({
      label: 'Πίνακες και σχέσεις',
      path: 'src/content/catalog',
      format: { data: 'json' },
      schema: {
        version: fields.integer({ label: 'Έκδοση', defaultValue: 1, validation: { isRequired: true, min: 1 } }),
        tables: fields.array(fields.object({
          key: key(), label: label(),
          fields: fields.array(fields.object({
            key: key(), label: label(),
            kind: fields.select({ label: 'Τύπος', defaultValue: 'text', options: [
              { label: 'Κείμενο', value: 'text' }, { label: 'Ακέραιος', value: 'integer' },
              { label: 'Ημερομηνία', value: 'date' }, { label: 'Σχέση', value: 'reference' }
            ] }),
            required: fields.checkbox({ label: 'Υποχρεωτικό', defaultValue: false }),
            target: fields.text({ label: 'Κλειδί πίνακα για σχέση' })
          }), { label: 'Πεδία · πρώτο πεδίο υποχρεωτικό κείμενο', itemLabel: p => p.fields.label.value })
        }), { label: 'Πίνακες', itemLabel: p => p.fields.label.value })
      }
    })
  }
})
