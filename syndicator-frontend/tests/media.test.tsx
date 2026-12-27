import { prepareArticle } from "../src/components/ArticleContent"
// @vitest-environment jsdom
import React from "react"
import { renderToStaticMarkup } from "react-dom/server"
import { expect, test } from "vitest"
import { FeedItem } from "../src/components/FeedItem"
import { Story } from "../src/components/Story"
import { fileSize } from "../src/lib/media"
import type { Item } from "../src/models"

const attachment = { title: null, mimeType: null, size: 1048576, durationSeconds: null }
const item: Item = {
	itemId: 1,
	feedId: 2,
	title: "Show",
	content: "Show notes",
	datetime: new Date(),
	updateTime: new Date(),
	author: null,
	link: null,
	unread: false,
	starred: false,
	metadata: {
		authors: [],
		categories: [],
		thumbnail: "https://example.org/art.jpg",
		rights: null,
		comments: null,
		episode: null,
		season: null,
		explicit: null,
		episodeType: null,
		attachments: [
			{ ...attachment, url: "https://example.org/movie.MP4?token=1", durationSeconds: 3661 },
			{ ...attachment, url: "https://example.org/listen", mimeType: "Audio/MPEG; codecs=mp3" },
			{ ...attachment, url: "https://example.org/document.pdf", mimeType: "application/pdf" },
			{ ...attachment, url: "javascript:bad()", mimeType: "video/mp4" }
		]
	}
}

function render(element: React.ReactElement) {
	const div = document.createElement("div")
	div.innerHTML = renderToStaticMarkup(element)
	return div
}

test("native players appear before notes with fallback links, no autoplay or duplicate artwork", () => {
	const body = render(<FeedItem item={item} />)
	expect(body.querySelectorAll('audio[controls][preload="none"],video[controls][preload="none"]')).toHaveLength(2)
	expect(body.querySelector("video")?.poster).toBe("")
	expect(body.querySelector("img, [autoplay]")).toBeNull()
	expect(body.querySelectorAll("a")).toHaveLength(3)
	expect(body.querySelector("ul a")?.getAttribute("href")).toContain("document.pdf")
	expect(body.innerHTML).not.toContain("javascript:")
	expect(body.textContent).toContain("1 MB · 1:01:01")
	expect(body.textContent).toContain("Load images once")
})

test("audio-only artwork waits for consent without hiding the player", () => {
	const metadata = { ...item.metadata!, attachments: [item.metadata!.attachments[1]] }
	const body = render(<FeedItem item={{ ...item, metadata }} />)
	expect(body.querySelector("[data-podcast=true] img")).toBeNull()
	expect(body.textContent).toContain("Load images once")
	expect(body.querySelector("audio")).not.toBeNull()
})

test.each([true, false])("list indicates media without mounting players, compact=%s", (compact) => {
	const row = render(<Story item={item} now={Date.now()} selected={false} compact={compact} select={() => {}} />)
	for (const label of ["Audio", "Video", "Attachment"])
		expect(row.querySelectorAll(`[aria-label="${label}"]`)).toHaveLength(1)
	expect(row.querySelector("video, audio")).toBeNull()
})

test("scales file sizes at binary boundaries", () => {
	expect([0, 1, 1024, 1024 ** 3].map(fileSize)).toEqual(["0 bytes", "1 byte", "1 KB", "1 GB"])
})

test("publisher markup cannot introduce inline styles or style sheets", () => {
	const content = '<p style="font-size:1px">Readable</p><style>body{display:none}</style>'
	const { fragment: body } = prepareArticle(content, true)
	expect(body.querySelector("p")?.textContent).toBe("Readable")
	expect(body.querySelector("style, [style]")).toBeNull()
})

test("only HTTPS images load with permission and web links open separately", () => {
	const html = `<a href="https://example.org/news">News</a><a href="file:///notes">Notes</a>
 <img src="https://example.org/photo" alt="Landscape" srcset="https://example.org/other 2x">
 <img src="http://example.org/photo"><img src="data:image/png;base64,AAAA">`
	const blocked = prepareArticle(html, false)
	expect(blocked.hasImages).toBe(true)
	expect(blocked.fragment.querySelector("[src],[srcset]")).toBeNull()
	expect(blocked.fragment.textContent).toContain("Landscape")
	const { fragment } = prepareArticle(html, true)
	expect(fragment.querySelectorAll("[src]")).toHaveLength(1)
	expect(fragment.querySelector("img[src]")?.getAttribute("referrerpolicy")).toBe("no-referrer")
	expect(fragment.querySelector("[srcset]")).toBeNull()
	expect(fragment.querySelectorAll("[href]")).toHaveLength(1)
	expect(fragment.querySelector('a[target="_blank"]')?.getAttribute("rel")).toBe("noopener noreferrer")
})
