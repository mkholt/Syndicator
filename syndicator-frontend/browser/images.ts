import type { Browser } from "playwright"
import assert from "node:assert/strict"

export default async function images(browser: Browser) {
	const page = await browser.newPage({ reducedMotion: "reduce" })
	page.setDefaultTimeout(6000)
	const feeds = ["Alpine", "Coastal"].map((name, i) => ({ name, id: i + 1, tags: [], unreadCount: 1 }))
	const items = feeds.map(({ name, id }) => ({
		title: `Report ${name}`,
		feedId: id,
		itemId: id,
		datetime: "2026-01-01",
		unread: true,
		starred: false,
		content: `<p>Notes</p><img src="https://images.example/${id}.png" alt="Mountain">`,
		metadata: { categories: [], attachments: [], thumbnail: `https://images.example/art${id}.png` }
	}))
	let userId = "reader"
	await page.route("**/api/**", (route) => {
		const data: Record<string, unknown> = {
			"auth/session": { userId, csrf: "test", providers: [], identities: [] },
			feeds,
			tags: [],
			items: { items, nextCursor: null }
		}
		return route.fulfill({ json: data[new URL(route.request().url()).pathname.slice(5)] })
	})
	const requests: string[] = []
	await page.route("https://images.example/**", (route) => {
		requests.push(route.request().url())
		return route.abort()
	})
	const article = page.frameLocator("article iframe")
	const once = page.getByRole("button", { name: "Show images for this article only" })
	const trust = page.getByRole("button", { name: "Always trust this feed" })
	async function setMode(mode: string) {
		await page.getByRole("button", { name: "Settings" }).click()
		const dialog = page.getByRole("dialog", { name: "Settings" })
		await dialog.getByRole("combobox", { name: "Remote images" }).click()
		await page.getByTitle(mode, { exact: true }).click()
		await dialog.getByRole("button", { name: "Done" }).click()
		await dialog.waitFor({ state: "hidden" })
	}
	try {
		await page.goto("http://localhost:3000/articles")
		await once.waitFor()
		await article.getByText("Notes").waitFor()
		assert.equal(requests.length, 0)
		await trust.click()
		await trust.waitFor({ state: "hidden" })
		await article.locator("img").waitFor({ state: "attached" })
		await page.locator("article img").waitFor({ state: "attached" })
		await page.reload()
		await article.locator("img").waitFor({ state: "attached" })
		await page.locator("[data-density] button").filter({ hasText: "Report Coastal" }).click()
		await article.getByText("Notes").waitFor()
		assert.equal(await article.locator("img").count(), 0)
		await once.waitFor()
		await trust.waitFor()
		await setMode("Only for trusted feeds")
		assert.equal(await once.count(), 0)
		await trust.waitFor()
		assert.ok(requests.every((url) => url.endsWith("1.png")))
		await setMode("Always")
		await article.locator("img").waitFor({ state: "attached" })
		await setMode("Never")
		await article.getByText("Notes").waitFor()
		assert.equal(await article.locator("img").count(), 0)
		assert.equal(await once.count(), 0)
		assert.equal(await trust.count(), 0)
		await setMode("Ask before loading")
		await once.waitFor()
		await page.locator("[data-density] button").filter({ hasText: "Report Alpine" }).click()
		await article.locator("img").waitFor({ state: "attached" })
		await page.getByRole("button", { name: "Settings" }).click()
		const dialog = page.getByRole("dialog", { name: "Settings" })
		const trusted = dialog.getByRole("combobox", { name: "Trusted feeds" })
		await trusted.click()
		await page.keyboard.press("Backspace")
		await dialog.getByText("Remote images", { exact: true }).click()
		await dialog.getByRole("button", { name: "Done" }).click()
		await once.waitFor()
		await trust.click()
		await article.locator("img").waitFor({ state: "attached" })
		await page.goto("http://localhost:3000/feed/edit")
		await page.getByText("Alpine", { exact: true }).click()
		const feedTrust = page.getByRole("switch", { name: "Trust this feed for remote images" })
		assert.ok(await feedTrust.isChecked())
		await feedTrust.click()
		await page.goto("http://localhost:3000/articles")
		await once.waitFor()
		await page.goto("http://localhost:3000/feed/edit")
		await page.getByText("Alpine", { exact: true }).click()
		assert.ok(!(await feedTrust.isChecked()))
		await feedTrust.click()
		await page.goto("http://localhost:3000/articles")
		await article.locator("img").waitFor({ state: "attached" })
		userId = "another"
		await page.reload()
		await once.waitFor()
		console.log("Remote image preferences passed")
	} finally {
		await page.close()
	}
}
