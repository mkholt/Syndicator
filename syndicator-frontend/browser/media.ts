import type { Browser } from "playwright"
import assert from "node:assert/strict"

// A short silent PCM WAV keeps the playback test offline and codec-independent.
function silence() {
	const samples = 8000 * 20
	const wav = Buffer.alloc(44 + samples, 128)
	wav.write("RIFF", 0)
	wav.writeUInt32LE(36 + samples, 4)
	wav.write("WAVEfmt ", 8)
	wav.writeUInt32LE(16, 16)
	wav.writeUInt16LE(1, 20)
	wav.writeUInt16LE(1, 22)
	wav.writeUInt32LE(8000, 24)
	wav.writeUInt32LE(8000, 28)
	wav.writeUInt16LE(1, 32)
	wav.writeUInt16LE(8, 34)
	wav.write("data", 36)
	wav.writeUInt32LE(samples, 40)
	return wav
}

export default async function media(browser: Browser) {
	const page = await browser.newPage({ reducedMotion: "reduce" })
	page.setDefaultTimeout(6000)
	let userId = "reader"
	const base = { feedId: 1, datetime: "2026-01-01", unread: true, starred: false }
	const audio = { url: "http://localhost:3000/show.wav", mimeType: "audio/wav", size: 1048576 }
	const items = [
		{ ...base, itemId: 1, title: "Show", metadata: { categories: [], attachments: [audio] } },
		{
			...base,
			itemId: 2,
			title: "Clip",
			metadata: { categories: [], attachments: [{ url: "http://localhost:3000/clip.mp4" }] }
		}
	]
	await page.route("**/api/**", (route) => {
		const data: Record<string, unknown> = {
			"auth/session": { userId, csrf: "test", providers: [], identities: [] },
			feeds: [{ id: 1, name: "Media", tags: [], unreadCount: 2 }],
			tags: [],
			items: { items, nextCursor: null }
		}
		return route.fulfill({ json: data[new URL(route.request().url()).pathname.slice(5)] })
	})
	const wav = silence()
	await page.route("**/show.wav", (route) => {
		const start = Number(
			route
				.request()
				.headers()
				.range?.match(/bytes=(\d+)-/)?.[1] ?? 0
		)
		return route.fulfill({
			status: 206,
			contentType: "audio/wav",
			body: wav.subarray(start),
			headers: { "Accept-Ranges": "bytes", "Content-Range": `bytes ${start}-${wav.length - 1}/${wav.length}` }
		})
	})
	const player = page.locator("article audio")
	try {
		await page.goto("http://localhost:3000/unread")
		await page.locator('[data-density] [aria-label="Audio"]').waitFor()
		const previousPlayer = await player.evaluateHandle(async (el: HTMLAudioElement) => {
			await el.play()
			el.currentTime = 7
			return el
		})
		await page.locator('[data-density] [aria-label="Video"]').click()
		await page.locator("video[controls]").waitFor()
		assert.equal(await previousPlayer.evaluate((el: HTMLAudioElement) => el.paused), true)
		await page.reload()
		await page.getByText(/Resume at/).waitFor()
		assert.equal(await player.evaluate((el: HTMLAudioElement) => el.paused), true)
		await player.evaluate((el: HTMLAudioElement) => el.play())
		await page.waitForFunction(() => (document.querySelector("audio")?.currentTime ?? 0) >= 7)
		userId = "other"
		await page.reload()
		await player.waitFor()
		assert.equal(await page.getByText(/Resume at/).count(), 0)
		userId = "reader"
		await page.reload()
		await player.evaluate(async (el: HTMLAudioElement) => {
			await el.play()
			el.currentTime = el.duration
		})
		await page.waitForFunction(() => document.querySelector("audio")?.ended)
		await page.reload()
		await player.waitFor()
		assert.equal(await page.getByText(/Resume at/).count(), 0)
		console.log("Media playback passed")
	} finally {
		await page.close()
	}
}
