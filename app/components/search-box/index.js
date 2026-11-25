Component({
  properties: { value: String, placeholder: { type: String, value: '搜索' }, loading: Boolean, disabled: Boolean },
  methods: {
    input(event) { if (!this.data.disabled) this.triggerEvent('input', { value: event.detail.value }) },
    search() { if (!this.data.loading && !this.data.disabled) this.triggerEvent('search') },
  },
})
