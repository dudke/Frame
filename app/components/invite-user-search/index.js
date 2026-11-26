Component({
  properties: { keyword: String, users: Array, selectedUser: Object, searching: Boolean, searched: Boolean, disabled: Boolean },
  methods: {
    input(event) { this.triggerEvent('input', { value: event.detail.value }) },
    search() { if (!this.data.disabled && !this.data.searching) this.triggerEvent('search') },
    select(event) { if (!this.data.disabled) this.triggerEvent('select', { id: event.currentTarget.dataset.id }) },
  },
})
