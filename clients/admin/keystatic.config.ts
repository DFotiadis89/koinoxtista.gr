import { config, singleton, fields } from '@keystatic/core'

const key = () => fields.text({ label: 'Κλειδί · π.χ. supplier_id', validation: { isRequired: true } })
const label = () => fields.text({ label: 'Τίτλος', validation: { isRequired: true } })

export default config({
  storage: { kind: 'local' },
  ui: { brand: { name: 'Κοινόχτιστα' } },
  singletons: {
    advertising: singleton({
      label: 'Διαφημίσεις · δημόσιος οδηγός',
      path: 'src/content/advertising',
      format: { data: 'json' },
      schema: {
        placement: fields.select({
          label: 'Θέση διαφήμισης',
          defaultValue: 'off',
          options: [
            { value: 'off', label: 'Χωρίς διαφημίσεις' },
            { value: 'footer', label: 'Α · Οριζόντια μετά το άρθρο' },
            { value: 'inline', label: 'Β · Μέσα στο άρθρο' },
            { value: 'sidebar', label: 'Γ · Δεξιά στήλη σε υπολογιστή' }
          ]
        }),
        googleSample: fields.checkbox({
          label: 'Δοκιμή Google Ad Manager μόνο σε τοπική προεπισκόπηση',
          defaultValue: false
        })
      }
    }),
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
