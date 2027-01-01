import type { Ref } from 'vue'

import { useDebounceFn } from '@vueuse/core'
import { isEqual, noop } from 'es-toolkit'
import { computed, ref, watch } from 'vue'
import { onBeforeRouteLeave } from 'vue-router'

const AUTO_SAVE_DELAY = 500

export type AutoSaveStatus = 'saved' | 'saving' | 'failed'

export interface UseAutoSaveOptions<T> {
  /** What the API has. `save` has to update it. */
  saved: Readonly<Ref<T>>
  save: (value: T) => Promise<unknown>
  /** To go back to what is saved. The API client already shows the error. */
  onRefused: () => void
}

const isRefusal = (error: unknown) => {
  const { statusCode = 0 } = error as { statusCode?: number }
  return statusCode >= 400 && statusCode < 500
}

/**
 * Saves a value shortly after it changes, one request at a time, and before leaving the page. When the API can't be
 * reached, the value is kept and the next change tries again.
 */
export const useAutoSave = <T>(value: Readonly<Ref<T>>, { saved, save, onRefused }: UseAutoSaveOptions<T>) => {
  const isSaving = ref(false)
  const hasFailed = ref(false)
  let running: Promise<void> | null = null

  const isSaved = () => isEqual(value.value, saved.value)

  const run = async () => {
    isSaving.value = true
    hasFailed.value = false
    try {
      let sent = value.value
      await save(sent)
      // Changes made during a request are sent after it.
      while (!isEqual(value.value, sent) && !isSaved()) {
        sent = value.value
        await save(sent)
      }
    }
    catch (e) {
      if (isRefusal(e)) {
        onRefused()
      }
      else {
        hasFailed.value = true
      }
      throw e
    }
    finally {
      running = null
      isSaving.value = false
    }
  }

  /** Saves right away. Fails if the value couldn't be saved. */
  const flush = async () => {
    if (!running && !isSaved()) {
      running = run()
    }
    await running
  }

  const flushLater = useDebounceFn(() => flush().catch(noop), AUTO_SAVE_DELAY)
  watch(value, () => flushLater())
  onBeforeRouteLeave(() => flush().catch(noop))

  const status = computed<AutoSaveStatus>(() => isSaving.value ? 'saving' : hasFailed.value && !isSaved() ? 'failed' : 'saved')

  return { flush, status }
}
