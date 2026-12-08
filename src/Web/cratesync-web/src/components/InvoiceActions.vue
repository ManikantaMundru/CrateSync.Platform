<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { CButton } from '@coreui/vue'
import { apiResponse } from '@/services/api'
import { useAuthStore } from '@/stores/auth'

const props = defineProps<{ pdfPath: string; invoiceNumber: string }>()
const auth = useAuthStore()
const busy = ref(false)
const error = ref('')
let version = 0

watch(
  () => [props.pdfPath, auth.me?.currentTenant?.tenantId],
  () => {
    version++
    busy.value = false
    error.value = ''
  }
)
onBeforeUnmount(() => { version++ })

async function openPdf(preview: boolean) {
  if (busy.value)
    return

  const request = ++version
  const path = props.pdfPath
  const filename = props.invoiceNumber.replace(/[^A-Za-z0-9-]/g, '_') + '.pdf'
  const popup = preview ? window.open('', '_blank') : null
  if (preview && !popup) {
    error.value = 'Allow popups to open the printable invoice.'
    return
  }
  if (popup)
    popup.opener = null

  busy.value = true
  error.value = ''
  try {
    const response = await apiResponse(path, { headers: { Accept: 'application/pdf' } })
    const blob = await response.blob()
    if (request !== version) {
      popup?.close()
      return
    }
    if (blob.type !== 'application/pdf')
      throw new Error('The server did not return a PDF.')

    const url = URL.createObjectURL(blob)
    if (popup) {
      popup.location.replace(url)
    } else {
      const link = document.createElement('a')
      link.href = url
      link.download = filename
      document.body.appendChild(link)
      link.click()
      link.remove()
    }
    window.setTimeout(() => URL.revokeObjectURL(url), 120000)
  } catch (exception) {
    popup?.close()
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to generate invoice PDF.'
  } finally {
    if (request === version)
      busy.value = false
  }
}
</script>

<template>
  <div>
    <div class="d-flex flex-wrap gap-2">
      <CButton color="primary" variant="outline" :disabled="busy" @click="openPdf(true)">
        View / Print invoice
      </CButton>
      <CButton color="primary" :disabled="busy" @click="openPdf(false)">
        {{ busy ? 'Generating…' : 'Download PDF' }}
      </CButton>
    </div>
    <p v-if="error" class="text-danger mt-2 mb-0" role="alert">{{ error }}</p>
  </div>
</template>
