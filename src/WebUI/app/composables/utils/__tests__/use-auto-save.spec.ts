import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick, ref } from 'vue'

import { useAutoSave } from '../use-auto-save'

const routeLeave = vi.hoisted(() => ({ handler: null as null | (() => Promise<void>) }))
vi.mock('vue-router', () => ({
  onBeforeRouteLeave: (handler: () => Promise<void>) => {
    routeLeave.handler = handler
  },
}))

const setup = () => {
  const value = ref(0)
  const saved = ref(0)
  const requests: { value: number, succeed: (savedValue?: number) => void, refuse: () => void, disconnect: () => void }[] = []
  const onRefused = vi.fn(() => {
    value.value = saved.value
  })
  const autoSave = useAutoSave(value, {
    saved,
    save: newValue => new Promise<void>((resolve, reject) => {
      requests.push({
        value: newValue,
        succeed: (savedValue = newValue) => {
          saved.value = savedValue
          resolve()
        },
        refuse: () => reject(Object.assign(new Error('refused'), { statusCode: 400 })),
        disconnect: () => reject(new Error('no response')),
      })
    }),
    onRefused,
  })
  const change = async (newValue: number) => {
    value.value = newValue
    await nextTick()
  }
  return { ...autoSave, value, requests, onRefused, change }
}

describe('useAutoSave', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('saves once after several quick changes', async () => {
    const { change, requests, status } = setup()

    await change(1)
    await change(2)
    expect(requests).toHaveLength(0)

    await vi.advanceTimersByTimeAsync(500)
    expect(requests.map(r => r.value)).toEqual([2])
    expect(status.value).toBe('saving')

    requests[0]!.succeed()
    await vi.advanceTimersByTimeAsync(0)
    expect(status.value).toBe('saved')
  })

  it('sends changes made during a request after it', async () => {
    const { change, requests } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    await change(2)
    await vi.advanceTimersByTimeAsync(500)
    expect(requests.map(r => r.value)).toEqual([1])

    requests[0]!.succeed()
    await vi.advanceTimersByTimeAsync(0)
    expect(requests.map(r => r.value)).toEqual([1, 2])
  })

  it('does not save what is already saved', async () => {
    const { change, requests } = setup()

    await change(1)
    await change(0)
    await vi.advanceTimersByTimeAsync(500)
    expect(requests).toHaveLength(0)
  })

  it('goes back to the saved value when the API refuses the new one', async () => {
    const { change, value, requests, onRefused, status } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    requests[0]!.refuse()
    await vi.advanceTimersByTimeAsync(1000)

    expect(onRefused).toHaveBeenCalledOnce()
    expect(value.value).toBe(0)
    expect(status.value).toBe('saved')
    expect(requests).toHaveLength(1)
  })

  it('keeps the new value when the API can not be reached, and tries again at the next change', async () => {
    const { change, value, requests, onRefused, status } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    requests[0]!.disconnect()
    await vi.advanceTimersByTimeAsync(1000)
    expect(onRefused).not.toHaveBeenCalled()
    expect(value.value).toBe(1)
    expect(status.value).toBe('failed')

    await change(2)
    await vi.advanceTimersByTimeAsync(500)
    requests[1]!.succeed()
    await vi.advanceTimersByTimeAsync(0)
    expect(requests.map(r => r.value)).toEqual([1, 2])
    expect(status.value).toBe('saved')
  })

  it('has nothing unsaved anymore once the change that failed is undone', async () => {
    const { change, requests, status } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    requests[0]!.disconnect()
    await vi.advanceTimersByTimeAsync(0)
    expect(status.value).toBe('failed')

    await change(0)
    expect(status.value).toBe('saved')
  })

  it('does not send back what the API changed', async () => {
    const { change, value, requests } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    value.value = 5
    requests[0]!.succeed(5)
    await vi.advanceTimersByTimeAsync(1000)
    expect(requests).toHaveLength(1)
  })

  it('tells who saves right away that it failed', async () => {
    const { change, flush, requests } = setup()

    await change(1)
    const saving = expect(flush()).rejects.toThrow('refused')
    requests[0]!.refuse()
    await saving
  })

  it('saves before leaving the page', async () => {
    const { change, requests } = setup()

    await change(1)
    const leaving = routeLeave.handler!()
    expect(requests.map(r => r.value)).toEqual([1])

    requests[0]!.succeed()
    await leaving
  })
})
