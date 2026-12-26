// @vitest-environment jsdom
import { test, expect } from "vitest"
import { parseOpml, exportOpml } from "../src/lib/opml"

test("nested and multi-tag subscriptions round-trip without losing query parameters", () => {
	const { entries, skipped } = parseOpml(`<opml><body>
		<outline text="世界"><outline text="Art &amp; music">
			<outline text="One &amp; Two" xmlUrl="https://example.org/?a=1&amp;b=2"/>
		</outline></outline>
		<outline text="News"><outline xmlUrl="https://example.org/?a=1&amp;b=2"/></outline>
		<outline xmlUrl="https://example.org/?a=1&amp;b=3"/>
		<outline text="Unsupported" type="link"/>
	</body></opml>`)
	expect(entries).toHaveLength(2)
	expect(entries[0].tags).toEqual(["世界", "Art & music", "News"])
	expect(entries[1].tags).toEqual([])
	expect(skipped).toHaveLength(1)
	expect(parseOpml(exportOpml(entries)).entries).toEqual(entries)
})

test("malformed, unsafe and oversized documents are not previews", () => {
	for (const xml of [
		"<rss/>",
		"<opml><body>",
		"<!DOCTYPE opml><opml/>",
		`<opml><body>${"<outline/>".repeat(5001)}</body></opml>`
	])
		expect(() => parseOpml(xml)).toThrow()
})

test("skipped outlines explain what needs fixing", () => {
	const { skipped } = parseOpml(`<opml><body>
		<outline text="Empty"/>
		<outline text="Local" xmlUrl="file:///feed.xml"/>
		<outline><outline xmlUrl="https://example.org/feed"/></outline>
	</body></opml>`)
	expect(skipped).toEqual([
		"Empty: missing feed URL",
		"Local: expected a valid HTTP or HTTPS feed URL",
		"Unnamed: missing folder name"
	])
})

test("push-only feeds are not portable subscriptions", () => {
	const xml = exportOpml([{ name: "Builds", url: null, tags: ["CI"] }])
	expect(xml).not.toContain("<outline")
})
