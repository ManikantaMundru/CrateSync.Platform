<script setup lang="ts">
import { computed, watch } from 'vue'

const props = defineProps<{
  label: string
  modelValue: string
  options: { value: string; label: string }[]
}>()
const emit = defineEmits<{ 'update:modelValue': [value: string] }>()
const selected = computed(() => props.options.some(option => option.value === props.modelValue)
  ? props.modelValue : props.options[0]?.value ?? '')
watch(selected, value => {
  if (value !== props.modelValue) emit('update:modelValue', value)
}, { immediate: true })
</script>

<template>
  <section class="report-panel">
    <header class="report-header">
      <label class="report-label">
        <span>{{ label }}</span>
        <select class="form-select form-select-sm" :value="selected"
          @change="emit('update:modelValue', ($event.target as HTMLSelectElement).value)">
          <option v-for="option in options" :key="option.value" :value="option.value">{{ option.label }}</option>
        </select>
      </label>
      <slot name="actions" />
    </header>
    <div class="report-content">
      <slot :report="selected" />
    </div>
  </section>
</template>

<style scoped>
.report-panel {
  min-width: 0;
  border: 1px solid var(--cui-border-color);
  border-radius: .75rem;
  background: var(--cui-body-bg);
  display: flex;
  flex-direction: column;
}
.report-header {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: .5rem;
  padding: .65rem .8rem;
  border-bottom: 1px solid var(--cui-border-color);
}
.report-label {
  display: flex;
  flex: 1 1 14rem;
  min-width: 0;
  align-items: center;
  gap: .6rem;
  font-size: .72rem;
  font-weight: 600;
  text-transform: uppercase;
  color: var(--cui-secondary-color);
}
.report-label select {
  flex: 1;
  min-width: 0;
  text-transform: none;
  font-weight: 500;
}
.report-content {
  padding: .8rem;
  min-width: 0;
  overflow: auto;
  max-height: 540px;
  flex: 1;
}
@media (max-width: 991px) {
  .report-content { max-height: 460px; }
}
</style>
