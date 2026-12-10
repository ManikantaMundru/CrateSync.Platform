<script setup lang="ts">
defineProps<{ title: string; description?: string }>()
</script>

<template>
  <section class="card h-100">
    <div class="card-body d-flex flex-column gap-3">
      <div>
        <h2 class="h5 mb-1">{{ title }}</h2>
        <p v-if="description" class="small text-body-secondary mb-0">{{ description }}</p>
      </div>
      <slot />
    </div>
  </section>
</template>
