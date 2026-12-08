<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { apiResponse } from '@/services/api'

const route = useRoute()
const endpoint = '/api/tenant/branding/logo'
const preview = ref('')
const selected = ref<File | null>(null)
const fileInput = ref<HTMLInputElement | null>(null)
const loading = ref(false)
const busy = ref(false)
const error = ref('')
const success = ref('')
let version = 0

function replacePreview(blob?: Blob) {
  if (preview.value)
    URL.revokeObjectURL(preview.value)

  preview.value = blob ? URL.createObjectURL(blob) : ''
}

async function load() {
  const request = ++version
  loading.value = true
  busy.value = false
  error.value = ''
  success.value = ''
  selected.value = null
  if (fileInput.value)
    fileInput.value.value = ''
  replacePreview()

  try {
    const response = await apiResponse(endpoint, { headers: { Accept: 'image/png' } }, true)
    if (response.status !== 404) {
      const blob = await response.blob()
      if (request === version)
        replacePreview(blob)
    }
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to load logo.'
  } finally {
    if (request === version)
      loading.value = false
  }
}

function choose(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0] ?? null
  error.value = ''
  selected.value = null
  if (file && file.size > 2 * 1024 * 1024) {
    error.value = 'Choose an image no larger than 2 MB.'
    return
  }
  selected.value = file
}

async function changeLogo(remove = false) {
  if (busy.value || loading.value || (!remove && !selected.value))
    return

  const request = version
  busy.value = true
  error.value = ''
  success.value = ''

  try {
    const body = new FormData()
    if (!remove && selected.value)
      body.append('file', selected.value)

    await apiResponse(endpoint, remove ? { method: 'DELETE' } : { method: 'PUT', body })
    if (request !== version)
      return

    await load()
    if (!error.value)
      success.value = remove ? 'Company logo removed.' : 'Company logo saved.'
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to update logo.'
  } finally {
    if (request === version)
      busy.value = false
  }
}

watch(() => route.params.tenantId, load, { immediate: true })
onBeforeUnmount(() => {
  version++
  replacePreview()
})
</script>

<template>
  <div class="card">
    <div class="card-body">
      <h2 class="h5">Company logo</h2>
      <p class="text-body-secondary">
        Your saved logo will be available for future invoices and other documents.
      </p>
      <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
      <div v-if="success" class="alert alert-success" role="status">{{ success }}</div>
      <p v-if="loading" role="status">Loading logo…</p>
      <div v-else class="border rounded p-3 mb-3 bg-light text-dark">
        <img
          v-if="preview"
          :src="preview"
          alt="Current company logo"
          style="max-width: 100%; max-height: 160px; object-fit: contain"
        />
        <span v-else>No uploaded logo</span>
      </div>
      <label for="tenant-logo" class="form-label">Choose a logo</label>
      <input
        id="tenant-logo"
        ref="fileInput"
        type="file"
        class="form-control"
        accept="image/png,image/jpeg,image/webp"
        :disabled="busy || loading"
        @change="choose"
      />
      <p class="form-text">PNG, JPEG or WebP. Maximum 2 MB and 2048 × 2048 pixels.</p>
      <div class="d-flex flex-wrap gap-2">
        <button type="button" class="btn btn-primary" :disabled="!selected || busy || loading" @click="changeLogo()">
          {{ preview ? 'Replace logo' : 'Upload logo' }}
        </button>
        <button type="button" class="btn btn-outline-danger" :disabled="!preview || busy || loading" @click="changeLogo(true)">
          Remove logo
        </button>
      </div>
    </div>
  </div>
</template>
