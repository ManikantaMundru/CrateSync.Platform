<script setup lang="ts">
defineProps<{ label: string; value: string | number; description?: string }>()
</script>

<template>
  <article class="card h-100">
    <div class="card-body d-flex flex-column gap-2">
      <span class="text-body-secondary small">{{ label }}</span>
      <strong class="fs-4 text-break">{{ value }}</strong>
      <small v-if="description" class="text-body-secondary">{{ description }}</small>
    </div>
  </article>
</template>
