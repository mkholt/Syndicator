// @vitest-environment jsdom
import React from "react"
import { renderToStaticMarkup } from "react-dom/server"
import { expect, test } from "vitest"
import { Story, storyDate } from "../src/components/Story"

const datetime = new Date("2026-12-26T08:30:00Z")
const now = datetime.getTime() + 7200000

test("recent dates are relative, older dates retain a local calendar date", () => {
	const relative = new Intl.RelativeTimeFormat(undefined, { numeric: "auto" })
	expect(storyDate(datetime, now)).toBe(relative.format(-2, "hour"))
	expect(storyDate(datetime, datetime.getTime())).toBe(relative.format(0, "second"))
	expect(storyDate(datetime, now + 7 * 86400000)).toBe(datetime.toLocaleDateString())
})

test("comfortable stories show a plain text preview and omit missing bylines", () => {
	const item = {
		itemId: 1,
		feedId: 2,
		title: "Snow",
		datetime,
		updateTime: datetime,
		metadata: null,
		author: null,
		link: null,
		unread: true,
		starred: false,
		content: "<p>Oslo &amp; Bergen</p><p>Weather</p><script>alert(1)</script>"
	}
	const render = (compact: boolean) =>
		renderToStaticMarkup(
			<Story item={item} now={now} compact={compact} feed="News" selected={false} select={() => {}} />
		)
	const html = render(false)
	expect(html).toContain("Oslo &amp; Bergen Weather")
	expect(html).not.toContain("alert")
	expect(html.match(/·/g)).toHaveLength(1)
	expect(html).toContain(`title="${datetime.toLocaleString()}"`)
	expect(render(true)).not.toContain("Oslo")
})
