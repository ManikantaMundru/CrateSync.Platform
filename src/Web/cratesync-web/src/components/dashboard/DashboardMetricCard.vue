<script setup lang="ts">
defineProps<{ label: string; value: string | number; description?: string; interactive?: boolean }>()
const emit = defineEmits<{ activate: [] }>()
</script>

<template>
  <component :is="interactive ? 'button' : 'article'" class="card h-100 metric-card text-start"
    :class="{ 'metric-interactive': interactive }" :type="interactive ? 'button' : undefined"
    @click="interactive && emit('activate')">
    <div class="card-body d-flex flex-column gap-1 p-2">
      <span class="text-body-secondary small">{{ label }}</span>
      <strong class="metric-value text-break">{{ value }}</strong>
      <small v-if="description" class="text-body-secondary">{{ description }}</small>
    </div>
  </component>
</template>

<style scoped>
.metric-value { font-size: clamp(.9rem, 1.15vw, 1.2rem); font-variant-numeric: tabular-nums; line-height: 1.25; overflow-wrap: anywhere; }
.card-body { min-width: 0; width: 100%; }
.metric-card { min-width: 0; color: inherit; }
.metric-interactive { cursor: pointer; }
.metric-interactive:hover, .metric-interactive:focus-visible { border-color: var(--cui-primary); }
.metric-interactive:focus-visible { outline: 2px solid var(--cui-primary); outline-offset: 2px; }
</style>
