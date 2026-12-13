<script setup lang="ts">
import { computed, ref } from 'vue'
import usage from '@/docs/usage.md?raw'

const query = ref('')
const sections = usage.split(/^## /m).slice(1).map(section => {
  const [heading, ...lines] = section.trim().split('\n')
  return { heading: heading ?? '', paragraphs: lines.join('\n').trim().split(/\n\s*\n/).filter(Boolean) }
})
const visible = computed(() => {
  const term = query.value.trim().toLowerCase()
  return sections.filter(section => !term ||
    [section.heading, ...section.paragraphs].join(' ').toLowerCase().includes(term))
})
function isScreenshot(text: string) { return text.startsWith('**Screenshot to add:**') }
function screenshotLabel(text: string) { return text.replace('**Screenshot to add:**', '').trim() }
</script>

<template>
  <section class="page-stack">
    <div class="page-heading">
      <div>
        <p class="eyebrow">Help &amp; documentation</p>
        <h1>Docs</h1>
        <p>Learn the CrateSync workflow. Actions depend on your assigned role and warehouse access.</p>
      </div>
    </div>
    <div class="section-block">
      <label for="docs-search" class="form-label">Search usage guide</label>
      <input id="docs-search" v-model="query" class="form-control" placeholder="Shipments, sales, reports…">
      <p v-if="!visible.length" class="mt-3">No matching topics.</p>
      <article v-for="section in visible" :key="section.heading" class="card mt-3">
        <div class="card-body">
          <h2 class="h5">{{ section.heading }}</h2>
          <template v-for="paragraph in section.paragraphs" :key="paragraph">
            <div v-if="isScreenshot(paragraph)" class="border rounded p-3 text-body-secondary small">
              <strong>Screenshot coming soon</strong>
              <p class="mb-0">{{ screenshotLabel(paragraph) }}</p>
            </div>
            <p v-else>{{ paragraph }}</p>
          </template>
        </div>
      </article>
    </div>
  </section>
</template>
