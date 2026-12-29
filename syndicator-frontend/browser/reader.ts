// With Vite running, execute yarn test:browser. Append --auth-only to test just sign-in and linking. No live account or feed downloads.
import { chromium, type Browser, type Locator } from "playwright"
import assert from "node:assert/strict"
import fs from "node:fs/promises"
import type { BaseTag } from "../src/models/base-tag.ts"
import type { Feed } from "../src/models/feed.ts"
import images from "./images.ts"
import media from "./media.ts"

type FixtureFeed = Pick<Feed, "id" | "name" | "tags" | "hasIcon" | "disabled" | "rootLink"> & {
	status: { feedId?: number; status: boolean; error?: string; syncTime: string } | null
}

declare global {
	interface Window {
		articleTransition?: ViewTransition | null
	}
}

async function boundsOf(locator: Locator) {
	const box = await locator.boundingBox()
	assert.ok(box, `Expected ${locator} to be visible`)
	return box
}

async function journey(browser: Browser, mobile: boolean) {
	const page = await browser.newPage(mobile ? { viewport: { width: 390, height: 844 }, hasTouch: true } : {})
	page.setDefaultTimeout(6000)
	const pageErrors: string[] = []
	page.on("pageerror", (e) => pageErrors.push(e.message))
	const feeds: FixtureFeed[] = []
	const tags: BaseTag[] = []
	const item = {
		itemId: 1,
		title: "Winter dispatch",
		link: "https://example.org/winter",
		content:
			'<p>Snow in Oslo</p><a href="https://example.org">Forecast</a><code>OSL</code>' +
			"<p>Weather report</p>".repeat(100),
		feedId: 1,
		datetime: "2026-01-01",
		unread: true,
		starred: false
	}
	let fail = true,
		offline = false,
		writes = 0,
		tagFailure = true
	const batch: (typeof item)[] = []
	const batches: number[][] = []
	let paging = false,
		pageRequests = 0,
		failPage = false
	let delayItems = false
	const { promise: loading, resolve: releaseItems } = Promise.withResolvers<void>()
	const imports: string[] = []
	let signedIn = false
	const provider = mobile ? "Microsoft" : "Google"
	await page.route("https://accounts.google.com/gsi/client", (route) =>
		route.fulfill({
			contentType: "text/javascript",
			body: `
		window.google = {accounts:{id:{
			initialize(options) { this.options = options },
			renderButton(parent) {
				const button = document.createElement('button')
				button.textContent = 'Sign in with Google'
				button.onclick = () => this.options.callback({credential:this.options.nonce + '-id'})
				parent.append(button)
			}
		}}}`
		})
	)
	await page.route("**/@azure_msal-browser.js*", (route) =>
		route.fulfill({
			contentType: "text/javascript",
			body: `
		export class PublicClientApplication {
			async initialize() {}
			async loginPopup({nonce,scopes}) {return {idToken:nonce + '-id',accessToken:scopes[0]}}
		}`
		})
	)
	await page.route("**/api/**", async (route) => {
		const request = route.request(),
			url = new URL(request.url()),
			path = url.pathname.slice(5)
		if (path === "auth/session")
			return route.fulfill({
				json: {
					userId: signedIn ? "fixture" : null,
					csrf: "test",
					identities: [],
					providers: [{ id: provider, settings: { clientId: "client", scope: "api-scope" } }]
				}
			})
		if (path === `auth/challenge/${provider}`) {
			assert.equal(request.headers()["x-csrf"], "test")
			return route.fulfill({ json: { nonce: "challenge" } })
		}
		if (path === `auth/${signedIn ? "link" : "login"}/${provider}`) {
			assert.equal(request.method(), "POST")
			assert.equal(request.headers()["x-csrf"], "test")
			const fields = request.postDataJSON()
			assert.equal(fields.code, signedIn ? "" : "ticket")
			assert.equal(fields.credentials.idToken, "challenge-id")
			assert.equal(fields.nonce, "challenge")
			assert.equal(fields.credentials.accessToken, mobile ? "api-scope" : undefined)
			signedIn = true
			return route.fulfill({ json: { error: null } })
		}
		if (path === "events") {
			// EventSource carries the reader guard in the URL instead of custom headers.
			assert.equal(signedIn, true)
			assert.equal(request.method(), "GET")
			assert.equal(request.headers().accept, "text/event-stream")
			assert.equal(url.searchParams.get("reader"), "fixture")
			return route.fulfill({ contentType: "text/event-stream", body: ": connected\n\n" })
		}
		assert.equal(request.headers()["x-reader"], "fixture")
		assert.equal(request.headers()["x-csrf"], "test")
		const body = request.postDataJSON(),
			params = url.searchParams
		if (request.method() !== "GET") writes++
		if (path === "feeds/1/icon")
			return route.fulfill({
				contentType: "image/svg+xml",
				body: '<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="800"><rect width="100%" height="100%"/></svg>'
			})
		if (path === "feeds/import") {
			imports.push(body.name)
			if (body.name === "Bergen" && imports.filter((name) => name === "Bergen").length === 1)
				return route.fulfill({ status: 503 })
			feeds.push({ ...body, id: feeds.length + 1, status: null, rootLink: null, hasIcon: false, disabled: false })
			return route.fulfill({ json: { created: true } })
		}
		if (path === "sync/feed/1") {
			assert.equal(request.method(), "PUT")
			feeds[0].status = { feedId: 1, status: true, syncTime: "2026-01-02" }
			return route.fulfill({ json: feeds[0].status })
		}
		if (path === "feeds/1") Object.assign(feeds[0], body)
		if (path === "feeds")
			return route.fulfill({
				json: feeds
					.filter((f) => !f.disabled || params.get("includeDisabled") === "true")
					.map((f) => ({
						...f,
						unreadCount: +(f.id === item.feedId && item.unread),
						starredCount: +(f.id === item.feedId && item.starred)
					}))
			})
		if (path === "tags" && body) {
			if (tagFailure) {
				tagFailure = false
				return route.fulfill({ status: 503 })
			}
			assert.deepEqual(Object.keys(body).sort(), ["color", "name"])
			const tag = { ...body, id: tags.length + 10 }
			tags.push(tag)
			return route.fulfill({ json: tag })
		}
		if (path === "tags") return route.fulfill({ json: tags })
		if (path === "tags/10") {
			if (body) Object.assign(tags[0], body)
			else tags.shift()
		}
		if (path === "items/mark") {
			assert.equal(request.method(), "PATCH")
			assert.equal(body.operation, "Read")
			batches.push(body.itemIds)
			for (const story of batch) if (body.itemIds.includes(story.itemId)) story.unread = false
			return route.fulfill({ status: 204 })
		}
		if (path === "items") {
			if (batch.length) return route.fulfill({ json: { items: batch, nextCursor: null } })
			if (!feeds.length) return route.fulfill({ json: { items: [], nextCursor: null } })
			if (delayItems) await loading
			if (paging) {
				const cursor = params.get("cursor")
				if (cursor) {
					pageRequests++
					if (failPage) return route.fulfill({ status: 503 })
					assert.equal(cursor, "page-two")
					return route.fulfill({
						json: {
							items: [
								{
									...item,
									unread: true,
									itemId: 2,
									title: "Second story",
									content: '<img src="https://images.example/slow.jpg" alt="Snow">'
								}
							],
							nextCursor: null
						}
					})
				}
				return route.fulfill({ json: { items: [item], nextCursor: "page-two" } })
			}
			if (offline) return route.fulfill({ status: 503 })
			const filter = params.get("filter")
			const matches =
				(filter === null || ((filter === "unread" || filter === "starred") && item[filter])) &&
				item.title.includes(params.get("search") || "")
			return route.fulfill({ json: { items: matches ? [item] : [], nextCursor: null } })
		}
		if (path === "items/1/mark") {
			if (fail) {
				fail = false
				await new Promise((r) => setTimeout(r, 350))
				return route.fulfill({ status: 500 })
			}
			if (body.operation === "Read") item.unread = false
			if (body.operation === "Star") item.starred = true
		}
		return route.fulfill({ status: 204 })
	})
	const go = (path: string) => page.goto("http://localhost:3000/" + path)
	const button = (name: string) => page.getByRole("button", { name, exact: true })
	const activate = async (locator: Locator) => {
		if (mobile) return locator.tap()
		await locator.waitFor()
		await locator.focus()
		await page.keyboard.press("Enter")
	}
	try {
		await go("")
		await page.getByLabel("Invitation or setup code").fill("ticket")
		if (mobile) assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
		await activate(button("Sign in with " + provider))
		await page.waitForURL("**/unread")
		if (mobile) {
			const trigger = button("Subscriptions")
			await trigger.waitFor()
			assert.ok((await boundsOf(trigger)).width <= 48)
			await activate(trigger)
			await button("Settings").waitFor()
			await page.setViewportSize({ width: 390, height: 420 })
			await page.waitForFunction(
				() => document.querySelector("[data-testid=sidebar-footer]")!.getBoundingClientRect().bottom <= innerHeight
			)
			await activate(button("Close subscriptions"))
			await button("Settings").waitFor({ state: "hidden" })
			await page.setViewportSize({ width: 390, height: 844 })
			await activate(button("Subscriptions"))
		}
		await activate(button("Settings"))
		const linked = page.waitForResponse((response) => response.url().endsWith(`auth/link/${provider}`))
		await activate(button(mobile ? "Link Microsoft" : "Sign in with Google"))
		assert.equal((await linked).status(), 200)
		await page.getByRole("dialog", { name: "Settings" }).waitFor({ state: "hidden" })
		await page.waitForURL("**/unread")
		assert.deepEqual(pageErrors, [])
		console.log(provider + " sign-in and linking passed")
		if (process.argv.includes("--auth-only")) return
		await go("tag/edit")
		for (let i = 0; i < 2; i++) await activate(button("Add tag"))
		const names = page.getByLabel("Tag name")
		await names.first().fill("News")
		await names.last().fill("Books")
		await activate(button("Pick color").first())
		await activate(button("Purple"))
		assert.equal(await page.getByLabel("Tag color").first().inputValue(), "#722ed1")
		await page.locator('input[value="722ed1" i]').fill("ab1234")
		await names.first().click()
		assert.equal(await page.getByLabel("Tag color").first().inputValue(), "#ab1234")
		await activate(button("Save").first())
		await page.getByText(/Change failed/).waitFor()
		assert.equal(await names.first().inputValue(), "News")
		await activate(
			page.getByRole("listitem").filter({ hasText: "Change failed" }).getByRole("button", { name: /Save/ })
		)
		await page.getByText("News", { exact: true }).waitFor()
		await activate(button("Save"))
		await page.getByText("Books", { exact: true }).waitFor()
		await activate(button("Edit").first())
		assert.equal(tags[0].color, "#ab1234")
		if (mobile) {
			const form = page.getByRole("list", { name: "Tags" }).locator("form")
			assert.equal(await form.evaluate((el) => el.scrollWidth <= el.clientWidth), true)
			for (const action of ["Pick color", "Save", "Cancel", "Delete"]) {
				const box = await boundsOf(button(action))
				assert.ok(box.x >= 0 && box.x + box.width <= page.viewportSize()!.width)
			}
		}
		await names.fill("Local")
		await page.getByLabel("Tag color").fill("#334455")
		await activate(button("Save"))
		await page.getByText("Local", { exact: true }).waitFor()
		await page.reload()
		await activate(button("Edit").first())
		assert.equal(await page.getByLabel("Tag color").inputValue(), "#334455")
		await activate(button("Delete"))
		await activate(button("OK"))
		await names.waitFor({ state: "detached" })
		assert.equal(tags.length, 1)
		await go("unread")
		await page.getByText("Welcome to Syndicator").waitFor()
		await activate(button("Add feed"))
		await page.getByRole("dialog", { name: "Add Feed" }).waitFor()
		await activate(button("Cancel"))
		await page.getByRole("dialog", { name: "Add Feed" }).waitFor({ state: "hidden" })
		await button("Import OPML").waitFor()
		const file = {
			name: "feeds.opml",
			mimeType: "",
			buffer: Buffer.from(
				'<opml><body><outline text="Oslo" xmlUrl="https://example.org/rss"/><outline text="Travel"><outline text="Bergen" xmlUrl="https://example.org/bergen"/></outline><outline text="Broken"/></body></opml>'
			)
		}
		const before = writes
		await page
			.locator("input[type=file]")
			.setInputFiles({ ...file, buffer: Buffer.from('<opml><body><outline text="Empty"/></body></opml>') })
		await page.getByRole("dialog", { name: "No feeds to import" }).waitFor()
		assert.equal(await button("Confirm import").count(), 0)
		await activate(button("Close").last())
		await page.locator("input[type=file]").setInputFiles(file)
		const preview = page.getByRole("dialog", { name: "Review subscriptions" })
		await preview.getByText(/feeds.opml · 2 unique feeds/).waitFor()
		await activate(button("Skipped (1)"))
		await preview.getByText(/Broken: missing/).waitFor()
		assert.equal(await preview.getByText("Oslo").count(), 0)
		await activate(button("All (3)"))
		await preview.getByLabel("Search subscriptions").fill("travel")
		await preview.getByText("Bergen", { exact: true }).waitFor()
		assert.equal(await preview.getByRole("listitem").count(), 1)
		await activate(button("Cancel"))
		assert.equal(writes, before)
		await page.locator("input[type=file]").setInputFiles(file)
		await activate(button("Confirm import"))
		await activate(button("Retry failures"))
		await button("Added (2)").waitFor()
		assert.deepEqual(imports.sort(), ["Bergen", "Bergen", "Oslo"])
		await activate(button("Close").last())
		if (mobile) await page.setViewportSize({ width: 320, height: 640 })
		feeds[0].hasIcon = true
		feeds[0].rootLink = "https://example.org/oslo/"
		feeds[1].name = "Bergen".repeat(100)
		await go("feed/edit")
		if (mobile) {
			const heading = page.getByRole("heading", { name: "Edit feeds" })
			await button("Add feed").waitFor()
			const header = heading.locator("xpath=ancestor::header")
			assert.ok((await boundsOf(header)).height <= 64)
			assert.ok(await header.evaluate((el) => el.scrollWidth <= el.clientWidth))
			await button("Sync all feeds").waitFor()
			assert.equal(await button("Import feeds").isVisible(), false)
			await activate(button("More feed actions"))
			for (const label of ["Add webhook", "Import feeds", "Export feeds"]) await button(label).waitFor()
			await activate(button("More feed actions"))
		}
		const oslo = page.getByTestId("feed-name").filter({ hasText: "Oslo" })
		const panel = oslo.locator('xpath=ancestor::*[@role="button"][1]')
		await activate(panel)
		assert.equal(await oslo.getByRole("link").count(), 0)
		const homepage = page.getByRole("link", { name: feeds[0].rootLink })
		await homepage.waitFor()
		assert.equal(await homepage.getAttribute("href"), feeds[0].rootLink)
		assert.equal(await homepage.getAttribute("target"), "_blank")
		const icons = page.locator('main img[title="Oslo"]')
		await icons.nth(1).waitFor()
		for (const [i, size] of [14, 32].entries()) {
			const icon = icons.nth(i)
			await icon.evaluate((img: HTMLImageElement) => img.decode())
			const bounds = await boundsOf(icon)
			assert.ok(bounds.width <= size && bounds.height <= size)
		}
		const input = page.getByRole("combobox", { name: "Tags" })
		assert.ok(
			await page
				.locator("[data-testid=feed-name]")
				.last()
				.evaluate((el) => el.scrollWidth > el.clientWidth)
		)
		assert.ok(await page.locator("main").evaluate((el) => el.scrollWidth <= el.clientWidth))
		feeds[1].name = "Bergen"
		await input.fill("Books")
		await input.press("Enter")
		await input.press("Escape")
		await activate(page.locator("button[type=submit]"))
		await page.getByText("Feed updated").waitFor()
		assert.deepEqual(feeds[0].tags, ["Books"])
		if (mobile) await page.setViewportSize({ width: 390, height: 844 })
		const disable = page.getByRole("checkbox", { name: "Disable feed" })
		await disable.check()
		await activate(page.locator("button[type=submit]"))
		await page.getByText("Show disabled feeds (1)").waitFor()
		await page.getByText("Oslo", { exact: true }).waitFor({ state: "hidden" })
		await page.getByRole("checkbox", { name: /Show disabled feeds/ }).check()
		await page.getByRole("link", { name: "View articles" }).waitFor()
		if (!(await disable.isVisible())) await activate(panel)
		await disable.uncheck()
		await activate(page.locator("button[type=submit]"))
		await page.getByText("Show disabled feeds (0)").waitFor()
		assert.deepEqual(feeds[0].tags, ["Books"])
		delayItems = true
		await go("unread")
		await page.getByRole("status").filter({ hasText: "Loading articles" }).waitFor()
		releaseItems()
		await page.locator("[data-density] small").filter({ hasText: "Oslo" }).waitFor()
		await page.locator('[data-density] [aria-label="Unread"]').waitFor()
		await page.locator("[data-density] [data-testid=excerpt]").waitFor()
		const selectedStory = page.locator('[data-density] [aria-current="true"]')
		const selectionColor = () => selectedStory.evaluate((el) => getComputedStyle(el).backgroundColor)
		const lightSelection = await selectionColor()
		if (!mobile) {
			assert.notEqual(lightSelection, "rgba(0, 0, 0, 0)")
			await selectedStory.focus()
			assert.equal(await selectedStory.evaluate((el) => getComputedStyle(el).outlineStyle), "solid")
		} else {
			assert.ok((await boundsOf(button("Subscriptions"))).height >= 44)
			await page.locator("[data-density] button").tap()
			assert.equal(await page.locator("[data-testid=tools]").isVisible(), false)
			assert.equal(await button("Subscriptions").isVisible(), false)
			assert.ok((await boundsOf(button("Back to articles"))).height >= 44)
			await page.setViewportSize({ width: 1200, height: 844 })
			await page.getByTestId("tools").waitFor()
			await selectedStory.waitFor()
			await page.setViewportSize({ width: 390, height: 844 })
			await button("Back to articles").waitFor()
			assert.equal(await page.locator("[data-reader-chrome]:visible").count(), 0)
		}
		await activate(button("Mark read (M)"))
		if (mobile) {
			await button("Mark unread (M)").waitFor()
			await button("Mark read (M)").waitFor()
			const reloaded = page.waitForResponse((r) => r.url().includes("/api/items?"))
			await activate(button("Mark read (M)"))
			await reloaded
			await button("Mark unread (M)").waitFor()
			await page.frameLocator("article iframe").getByText("Snow in Oslo", { exact: true }).waitFor()
			await activate(button("Back to articles"))
			await page.getByText("You’re all caught up!").waitFor()
			await button("Subscriptions").waitFor()
			await page.getByTestId("tools").waitFor()
			item.unread = true
		} else {
			await page.getByText("You’re all caught up!").waitFor()
			await page.frameLocator("article iframe").getByText("Snow in Oslo", { exact: true }).waitFor()
			await page
				.getByRole("menuitem", { name: /Unread/ })
				.getByTitle("1")
				.waitFor()
		}
		fail = true
		await go("articles")
		if (mobile) await page.locator("[data-density] button").tap()
		await page.frameLocator("article iframe").getByText("Snow in Oslo", { exact: true }).waitFor()
		const article = page.locator("main article")
		async function checkArticleTheme() {
			const frame = page.frameLocator("article iframe")
			await frame.locator("code").waitFor()
			assert.equal(await frame.locator('link[rel="stylesheet"]').count(), 1)
			assert.equal(await frame.locator("style, [style]").count(), 0)
			const properties = ["font-family", "font-size", "line-height", "color", "background-color", "color-scheme"]
			const read = (el: Element, keys: string[]) => keys.map((key) => getComputedStyle(el).getPropertyValue(key))
			assert.deepEqual(await frame.locator("html").evaluate(read, properties), await article.evaluate(read, properties))
			for (const tag of ["a", "code"]) {
				const expected = await article.evaluate((el, tag) => {
					const probe = el.appendChild(document.createElement(tag))
					const { color, fontFamily } = getComputedStyle(probe)
					probe.remove()
					return [color, fontFamily]
				}, tag)
				assert.deepEqual(await frame.locator(tag).evaluate(read, ["color", "font-family"]), expected)
			}
		}
		await checkArticleTheme()
		assert.equal(await article.evaluate((el) => getComputedStyle(el).fontSize), "18px")
		await article.evaluate((el) => {
			el.focus()
			el.scrollTop = 180
		})
		const help = page.getByRole("dialog", { name: "Keyboard shortcuts" })
		await page.keyboard.press("Shift+Slash")
		await help.getByText("Shift + T").waitFor()
		const beforeHelp = writes
		await page.keyboard.press("m")
		await page.keyboard.press("Escape")
		await help.waitFor({ state: "hidden" })
		assert.equal(writes, beforeHelp)
		const refreshed = page.waitForResponse((r) => r.url().includes("/api/items"))
		await page.keyboard.press("r")
		await refreshed
		assert.equal(await article.evaluate((el) => el.scrollTop), 180)
		assert.ok(await article.evaluate((el) => el === document.activeElement))
		await activate(button("Mark read (M)"))
		await button("Mark unread (M)").waitFor()
		await activate(button("Star (S)"))
		await button("Mark read (M)").waitFor()
		await button("Unstar (S)").waitFor()
		await Promise.all([
			page.waitForResponse(
				(r) => r.url().endsWith("/api/items/1/mark") && r.request().postDataJSON().operation === "Read"
			),
			activate(button("Mark read (M)"))
		])
		assert.equal(item.unread, false)
		assert.equal(item.starred, true)
		if (mobile) await activate(button("Back to articles"))
		await go("starred")
		await page.reload()
		const search = page.getByLabel("Search title or author")
		await search.press("Shift+Slash")
		assert.equal(await search.inputValue(), "?")
		assert.equal(await help.isVisible(), false)
		await search.fill("missing")
		await search.press("Enter")
		await page.getByText(/No articles matching/).waitFor()
		await activate(button("Clear search"))
		assert.equal(await search.inputValue(), "")
		await search.fill("Winter")
		await search.press("Enter")
		await page.locator("[data-density] button").waitFor()
		if (mobile) await page.locator("[data-density] button").tap()
		await page.frameLocator("article iframe").getByText("Snow in Oslo", { exact: true }).waitFor()
		offline = true
		await page.reload()
		await button("Retry").waitFor()
		offline = false
		await activate(button("Retry"))
		await page.locator("[data-density] button").waitFor()
		await go("feed/edit")
		if (mobile) await activate(button("More feed actions"))
		const pending = page.waitForEvent("download")
		await activate(button("Export feeds"))
		const xml = await fs.readFile(await (await pending).path(), "utf8")
		assert.match(xml, /Books/)
		assert.match(xml, /example.org\/rss/)
		if (mobile) {
			await go("articles")
			await page.locator("[data-density] button").waitFor()
			await activate(button("Subscriptions"))
			await button("Settings").waitFor()
			await page.keyboard.press("j")
		} else {
			await activate(button("Collapse sidebar"))
			await page.reload()
			await button("Expand sidebar").waitFor()
			await page.getByRole("menuitem", { name: /All articles/ }).click()
			await page.waitForURL("**/articles")
		}
		const logo = await boundsOf(page.getByTestId("sidebar-logo"))
		assert.ok(logo.width <= 34 && logo.height <= 34)
		await activate(button("Settings"))
		const dialog = page.getByRole("dialog", { name: "Settings" })
		const settings = mobile ? page.getByRole("main") : dialog
		if (mobile) {
			await page.waitForURL("**/settings")
			await page.getByRole("heading", { name: "Settings" }).waitFor()
			await button("Settings").waitFor({ state: "hidden" })
			assert.equal(await dialog.count(), 0)
		}
		await settings.waitFor()
		const previousWrites = writes
		await page.keyboard.press("s")
		await page.keyboard.press("m")
		await settings.getByText("Compact").click()
		await settings.getByText("Dark", { exact: true }).click()
		for (const size of [16, 18, 21, 24]) {
			const label = settings.getByText(`${size} px`, { exact: true })
			assert.equal(await label.evaluate((el) => getComputedStyle(el).fontSize), `${size}px`)
		}
		await settings.getByText("21 px").click()
		await activate(button("Done"))
		if (mobile) await page.waitForURL("**/articles")
		else {
			await activate(button("Expand sidebar"))
			await page.getByRole("heading", { name: "Syndicator" }).waitFor()
		}
		assert.equal(await page.locator("[data-night]").evaluate((el) => getComputedStyle(el).colorScheme), "dark")
		assert.equal(writes, previousWrites)
		await page.locator("[data-density=compact] button").waitFor()
		if (!mobile) {
			await checkArticleTheme()
			assert.notEqual(await selectionColor(), lightSelection)
		}
		assert.equal(await article.evaluate((el) => getComputedStyle(el).fontSize), "21px")
		assert.equal(await page.locator("[data-density] [data-testid=excerpt]").count(), 0)
		await go("unread")
		await page.getByText("You’re all caught up!").waitFor()
		item.starred = false
		await go("starred")
		await page.getByText(/No starred articles/).waitFor()
		feeds[0].status = { status: false, error: "Publisher offline", syncTime: "2026-01-01" }
		await go("feed/edit")
		await activate(button("Failed"))
		await page.getByText("Oslo", { exact: true }).waitFor()
		assert.equal(await page.getByText("Bergen", { exact: true }).count(), 0)
		await activate(button("Successful"))
		await page.getByText("No matching feeds").waitFor()
		await activate(button("All"))
		await page.getByText("Bergen", { exact: true }).waitFor()
		if (mobile) {
			await page.setViewportSize({ width: 320, height: 640 })
			for (const [path, heading] of [
				["unread", "Unread"],
				["starred", "Starred"],
				["articles", "All articles"],
				[`tag/${tags[0].id}`, "Books"]
			]) {
				await go(path)
				const header = page.locator("header[data-reader-chrome]")
				await header.getByRole("heading", { name: heading }).waitFor()
				await header.getByRole("button", { name: "Subscriptions" }).waitFor()
				if (path.startsWith("tag/")) await header.getByRole("switch").waitFor()
				assert.ok((await boundsOf(page.getByTestId("tools"))).y <= 60)
				assert.ok((await boundsOf(page.getByTestId("tools"))).height <= 44)
			}
			feeds[0].name = "Oslo".repeat(50)
		}
		await go("feed/1")
		const publisher = page.getByRole("heading").getByRole("link", { name: feeds[0].name })
		assert.equal(await publisher.getAttribute("href"), feeds[0].rootLink)
		assert.equal(await publisher.getAttribute("target"), "_blank")
		await page.getByText(/Sync failed: Publisher offline/).waitFor()
		if (mobile) {
			const header = page.locator("header[data-reader-chrome]")
			await activate(header.getByRole("button", { name: "Subscriptions" }))
			await activate(button("Close subscriptions"))
			assert.ok((await boundsOf(header)).height <= 64)
			assert.ok((await boundsOf(page.getByTestId("tools"))).height <= 44)
			assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
			feeds[0].name = "Oslo"
			await page.setViewportSize({ width: 390, height: 844 })
		}
		await activate(button("Retry sync"))
		await page.getByText(/Sync failed: Publisher offline/).waitFor({ state: "hidden" })
		await button("Sync").waitFor()
		await go("feed/edit")
		await activate(button("Successful"))
		await page.getByText("Oslo", { exact: true }).waitFor()
		assert.equal(await page.getByText("Bergen", { exact: true }).count(), 0)
		// Keep the lead image pending until the article transition finishes.
		let imageRequests = 0
		const { promise: slowImage, resolve: releaseImage } = Promise.withResolvers<void>()
		await page.route("**/slow.jpg", async (route) => {
			imageRequests++
			assert.equal(route.request().headers().referer, undefined)
			await slowImage
			await route.abort()
		})
		await page.addInitScript(() => {
			const start = document.startViewTransition.bind(document)
			document.startViewTransition = (callback) => {
				window.articleTransition = start(callback)
				return window.articleTransition
			}
		})
		paging = true
		item.unread = true
		await go("articles")
		await button("Load more").waitFor()
		if (mobile) {
			await activate(button("Load more"))
			await page.locator("[data-density] button").filter({ hasText: "Second story" }).tap()
		} else {
			await page.frameLocator("article iframe").getByText("Snow in Oslo", { exact: true }).click()
			await page.keyboard.press("j")
		}
		await page.getByRole("heading", { name: "Second story" }).waitFor()
		await button("Show images for this article only").waitFor()
		assert.equal(imageRequests, 0)
		await Promise.all([page.waitForRequest("**/slow.jpg"), activate(button("Show images for this article only"))])
		const photo = page.frameLocator("article iframe").locator("img")
		await photo.waitFor({ state: "attached" })
		assert.equal(imageRequests, 1)
		if (!mobile) {
			await page.waitForFunction(
				() => window.articleTransition && !("activeViewTransition" in document && document.activeViewTransition)
			)
			await page.evaluate(() => window.articleTransition!.ready)
			assert.equal(await photo.evaluate((img: HTMLImageElement) => img.complete), false)
			await page.emulateMedia({ reducedMotion: "reduce" })
			await page.evaluate(() => {
				window.articleTransition = null
			})
			await page.keyboard.press("k")
			await page.getByRole("heading", { name: "Winter dispatch" }).waitFor()
			assert.equal(await page.evaluate(() => window.articleTransition), null)
			await page.emulateMedia({ reducedMotion: "no-preference" })
		}
		releaseImage()
		assert.equal(pageRequests, 1)
		await page.reload()
		await button("Load more").waitFor()
		if (mobile) {
			await page.locator("[data-density] button").filter({ hasText: "Winter dispatch" }).tap()
			const footer = page.locator("article footer")
			assert.equal(await footer.getByRole("link", { name: "Open" }).getAttribute("href"), item.link)
			await activate(footer.getByRole("button", { name: "Throw" }))
		} else {
			failPage = true
			await activate(button("Throw (T)"))
			await button("Retry next page").waitFor()
			assert.equal(item.unread, true)
			await page.getByRole("heading", { name: "Winter dispatch" }).waitFor()
			failPage = false
			await page.keyboard.press("t")
		}
		await page.getByRole("heading", { name: "Second story" }).waitFor()
		if (mobile) {
			await activate(button("Back to articles"))
			assert.equal(
				await page.locator("[data-density] [aria-current=true]").evaluate((el) => getComputedStyle(el).boxShadow),
				"none"
			)
		}
		await button("Mark 1 loaded as read").waitFor()
		assert.equal(item.unread, false)

		batch.push(item, ...[2, 3, 4].map((itemId) => ({ ...item, itemId, title: `Story ${itemId}`, unread: true })))
		await page.reload()
		await activate(button("Select articles"))
		const checkbox = (title: string) => page.getByRole("checkbox", { name: `Select ${title}` })
		assert.ok(await checkbox(item.title).isDisabled())
		const pick = async (id: number) => {
			if (mobile)
				await page
					.locator("label")
					.filter({ hasText: `Story ${id}` })
					.tap()
			else await checkbox(`Story ${id}`).press("Space")
		}
		await pick(3)
		await activate(button("Cancel"))
		await activate(button("Select articles"))
		assert.ok(await button("Mark 0 selected as read").isDisabled())
		await pick(2)
		await pick(4)
		await activate(button("Mark 2 selected as read"))
		await button("Mark 1 loaded as read").waitFor()
		assert.deepEqual(batches, [[2, 4]])
		assert.deepEqual(pageErrors, [])
		console.log(mobile ? "Touch passed" : "Keyboard passed")
	} catch (e) {
		console.error((await page.locator("body").innerText()).slice(0, 800))
		throw e
	} finally {
		await page.close()
	}
}

const browser = await chromium.launch({ executablePath: process.env.CHROMIUM })
try {
	for (const mobile of [false, true]) await journey(browser, mobile)
	if (!process.argv.includes("--auth-only")) {
		await media(browser)
		await images(browser)
	}
} finally {
	await browser.close()
}
