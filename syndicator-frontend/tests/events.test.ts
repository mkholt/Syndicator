import { afterEach, expect, test, vi } from "vitest"
import { QueryClient } from "@tanstack/react-query"
import { watchReader } from "../src/hooks/useReaderEvents"
import { keys } from "../src/hooks/keys"

class Stream {
	static current: Stream
	constructor(public url: string) {
		Stream.current = this
	}
	onopen!: () => void
	onmessage!: (event: { data: string }) => void
	close = vi.fn()
}

afterEach(() => {
	vi.unstubAllGlobals()
	vi.useRealTimers()
})

test("live events refresh lists and counts, coalesce bursts, reconcile on reconnect and stop on unmount", () => {
	vi.useFakeTimers()
	vi.stubGlobal("EventSource", Stream)
	const client = new QueryClient()
	const invalidate = vi.spyOn(client, "invalidateQueries")
	const notify = vi.fn()
	const stop = watchReader("one", client, notify)
	const stream = Stream.current
	expect(stream.url).toBe("/api/events?reader=one")
	stream.onmessage({ data: "changed" })
	vi.advanceTimersByTime(250)
	expect(invalidate).toHaveBeenCalledWith({ queryKey: keys.feeds })
	expect(invalidate).toHaveBeenCalledWith({ queryKey: keys.items })
	expect(notify).not.toHaveBeenCalled()
	stream.onmessage({ data: JSON.stringify({ itemId: 17, count: 1 }) })
	stream.onmessage({ data: "changed" })
	vi.advanceTimersByTime(750)
	expect(notify).toHaveBeenCalledExactlyOnceWith({ itemId: 17, count: 1 })
	expect(invalidate).toHaveBeenCalledTimes(4)
	stream.onopen()
	vi.advanceTimersByTime(250)
	expect(invalidate).toHaveBeenCalledTimes(6)
	stream.onmessage({ data: JSON.stringify({ itemId: 17, count: 1 }) })
	stop()
	vi.advanceTimersByTime(30_000)
	expect(notify).toHaveBeenCalledTimes(1)
	expect(stream.close).toHaveBeenCalledOnce()
})

test("pending marks delay reconciliation and an in-flight cursor does not hold up counters", () => {
	vi.useFakeTimers()
	vi.stubGlobal("EventSource", Stream)
	const client = new QueryClient()
	const invalidate = vi.spyOn(client, "invalidateQueries")
	vi.spyOn(client, "isMutating").mockReturnValueOnce(1)
	const fetching = vi
		.spyOn(client, "isFetching")
		.mockImplementation((filters) => (filters?.queryKey === keys.items ? 1 : 0))
	const stop = watchReader("one", client, vi.fn())
	Stream.current.onmessage({ data: "changed" })
	vi.advanceTimersByTime(250)
	expect(invalidate).not.toHaveBeenCalled()
	vi.advanceTimersByTime(250)
	expect(invalidate).toHaveBeenCalledExactlyOnceWith({ queryKey: keys.feeds })
	fetching.mockReturnValue(0)
	vi.advanceTimersByTime(250)
	expect(invalidate).toHaveBeenCalledTimes(2)
	expect(invalidate).toHaveBeenLastCalledWith({ queryKey: keys.items })
	stop()
})

test("a sync batch and rapid deliveries produce one linked summary, then at most one per 15 seconds", () => {
	vi.useFakeTimers()
	vi.stubGlobal("EventSource", Stream)
	const notify = vi.fn()
	const stop = watchReader("one", new QueryClient(), notify)
	const send = (itemId: number, count: number) => Stream.current.onmessage({ data: JSON.stringify({ itemId, count }) })
	send(500, 300)
	send(501, 1)
	vi.advanceTimersByTime(750)
	expect(notify).toHaveBeenCalledExactlyOnceWith({ itemId: 501, count: 301 })
	for (let i = 1; i <= 10; i++) {
		send(501 + i, 1)
		vi.advanceTimersByTime(1000)
	}
	expect(notify).toHaveBeenCalledTimes(1)
	vi.advanceTimersByTime(5000)
	expect(notify).toHaveBeenCalledTimes(2)
	expect(notify).toHaveBeenLastCalledWith({ itemId: 511, count: 10 })
	stop()
})
