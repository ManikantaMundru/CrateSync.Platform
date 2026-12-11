<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useTenantSettingsStore } from '@/stores/tenantSettings'
import type { FinanceSettings } from '@/services/financeSettings'

const route = useRoute()
const store = useTenantSettingsStore()
const form = ref<FinanceSettings | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const success = ref('')
let version = 0

function example(prefix: string, format: FinanceSettings['numberFormat']) {
  const now = new Date()
  const year = String(now.getUTCFullYear())
  const month = String(now.getUTCMonth() + 1).padStart(2, '0')
  return [prefix.toUpperCase(), ...(format === 'Simple' ? [] : format === 'Year' ? [year] : [year, month]), '000001'].join('-')
}

const invoiceExample = computed(() => form.value ? example(form.value.invoicePrefix, form.value.numberFormat) : '')
const creditExample = computed(() => form.value ? example(form.value.creditNotePrefix, form.value.numberFormat) : '')

async function load() {
  const request = ++version
  form.value = null
  loading.value = true
  saving.value = false
  error.value = ''
  success.value = ''
  try {
    const result = (await store.getSettings(String(route.params.tenantId))).finance
    if (!result) throw new Error('Finance settings are not available.')
    if (request === version)
      form.value = { ...result }
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to load finance settings.'
  } finally {
    if (request === version)
      loading.value = false
  }
}

function optionalNumber(value: number | null | string) {
  return value === null || value === '' ? null : Number(value)
}

async function save() {
  if (!form.value || saving.value)
    return

  const request = version
  saving.value = true
  error.value = ''
  success.value = ''
  try {
    const payload = {
      ...form.value,
      defaultPaymentTermsDays: optionalNumber(form.value.defaultPaymentTermsDays),
      defaultTaxRate: optionalNumber(form.value.defaultTaxRate),
    }
    await store.patch(String(route.params.tenantId), { finance: payload })
    if (request === version)
      success.value = 'Finance settings saved.'
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to save finance settings.'
  } finally {
    if (request === version)
      saving.value = false
  }
}

watch(() => route.params.tenantId, load, { immediate: true })
onBeforeUnmount(() => { version++ })
</script>

<template>
  <div>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <div v-if="success" class="alert alert-success" role="status">{{ success }}</div>
    <p v-if="loading" role="status">Loading finance settings…</p>
    <button v-else-if="!form" type="button" class="btn btn-outline-primary" @click="load">Retry</button>

    <form v-if="form" class="card" @submit.prevent="save">
      <div class="card-body">
        <fieldset :disabled="saving">
          <h2 class="h5">Payment terms</h2>
          <label for="default-terms" class="form-label">Default customer payment terms (days)</label>
          <input id="default-terms" v-model.number="form.defaultPaymentTermsDays" type="number" min="0" max="365" step="1" class="form-control" placeholder="Not configured" />
          <p class="form-text">Customer-specific payment terms take priority. Zero means due immediately.</p>

          <hr />
          <h2 class="h5">Document numbering</h2>
          <div class="form-check mb-2">
            <input id="sequential-invoices" v-model="form.sequentialInvoices" type="checkbox" class="form-check-input" />
            <label for="sequential-invoices" class="form-check-label">Automatically number customer invoices sequentially</label>
          </div>
          <div class="form-check mb-3">
            <input id="sequential-credits" v-model="form.sequentialCreditNotes" type="checkbox" class="form-check-input" />
            <label for="sequential-credits" class="form-check-label">Automatically number customer credit notes</label>
          </div>
          <div class="row g-3">
            <div class="col-md-4">
              <label for="invoice-prefix" class="form-label">Invoice prefix</label>
              <input id="invoice-prefix" v-model="form.invoicePrefix" class="form-control" maxlength="20" required pattern="[A-Za-z0-9\-]+" />
              <small class="text-body-secondary">{{ invoiceExample }}</small>
            </div>
            <div class="col-md-4">
              <label for="credit-prefix" class="form-label">Credit note prefix</label>
              <input id="credit-prefix" v-model="form.creditNotePrefix" class="form-control" maxlength="20" required pattern="[A-Za-z0-9\-]+" />
              <small class="text-body-secondary">{{ creditExample }}</small>
            </div>
            <div class="col-md-4">
              <label for="number-format" class="form-label">Number format</label>
              <select id="number-format" v-model="form.numberFormat" class="form-select">
                <option value="Simple">Prefix / Sequence</option>
                <option value="Year">Prefix / Year / Sequence</option>
                <option value="Month">Prefix / Year / Month / Sequence</option>
              </select>
            </div>
          </div>
          <p class="form-text">Examples only. Sequences do not reset when the prefix or date changes. Existing documents retain their numbers.</p>

          <hr />
          <h2 class="h5">Tax preferences</h2>
          <label for="default-tax" class="form-label">Default tax rate (%)</label>
          <input id="default-tax" v-model.number="form.defaultTaxRate" type="number" min="0" max="100" step="0.01" class="form-control" />
          <div class="form-check mt-2">
            <input id="tax-inclusive" v-model="form.taxInclusivePricing" type="checkbox" class="form-check-input" />
            <label for="tax-inclusive" class="form-check-label">Prices include tax</label>
          </div>
          <p class="form-text">Stored for future tax calculation support. These preferences do not yet change invoice amounts.</p>

          <hr />
          <h2 class="h5">Invoice payment and footer details</h2>
          <label for="bank-details" class="form-label">Bank details</label>
          <textarea id="bank-details" v-model="form.bankDetails" rows="3" maxlength="1000" class="form-control mb-3" />
          <label for="payment-instructions" class="form-label">Payment instructions</label>
          <textarea id="payment-instructions" v-model="form.paymentInstructions" rows="3" maxlength="1000" class="form-control mb-3" />
          <label for="invoice-footer" class="form-label">Invoice footer</label>
          <textarea id="invoice-footer" v-model="form.invoiceFooter" rows="3" maxlength="1000" class="form-control" />
          <p class="form-text">Only authorized financial users can access these settings. Document rendering will use them in a later release.</p>

          <button type="submit" class="btn btn-primary mt-3">{{ saving ? 'Saving…' : 'Save finance settings' }}</button>
        </fieldset>
      </div>
    </form>
  </div>
</template>
