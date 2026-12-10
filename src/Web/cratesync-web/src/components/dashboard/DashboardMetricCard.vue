<script setup lang="ts">
defineProps<{ label: string; value: string | number; description?: string }>()
</script>

<template>
  <article class="card h-100">
    <div class="card-body d-flex flex-column gap-1 p-2">
      <span class="text-body-secondary small">{{ label }}</span>
      <strong class="metric-value text-break">{{ value }}</strong>
      <small v-if="description" class="text-body-secondary">{{ description }}</small>
    </div>
  </article>
</template>

<style scoped>
.metric-value { font-size: clamp(.9rem, 1.15vw, 1.2rem); font-variant-numeric: tabular-nums; line-height: 1.25; overflow-wrap: anywhere; }
.card-body { min-width: 0; }
</style>
