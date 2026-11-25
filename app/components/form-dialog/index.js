Component({
  options: { styleIsolation: 'apply-shared' },
  properties: { title: String, busy: Boolean },
  methods: { noop() {}, close() { if (!this.data.busy) this.triggerEvent('close') } },
})
