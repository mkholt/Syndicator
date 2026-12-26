export type Subscription = { name: string; url: string; tags: string[] }
export type Entry = Subscription & { status: "ready" | "created" | "existing" | "failed" }
export const maxBytes = 2 * 1024 * 1024

export function parseOpml(xml: string) {
	if (/<!DOCTYPE/i.test(xml)) throw Error("Document types are not supported")
	const doc = new DOMParser().parseFromString(xml, "application/xml")
	const bodies = doc.documentElement.querySelectorAll(":scope > body")
	if (doc.documentElement.tagName !== "opml" || doc.querySelector("parsererror") || bodies.length !== 1)
		throw Error("Expected an OPML document with one body")
	const feeds = new Map<string, Entry>()
	const skipped: string[] = []
	let count = 0
	function visit(parent: Element, folders: string[], depth = 0) {
		if (depth > 32) throw Error("Folders are nested too deeply")
		for (const node of parent.children) {
			if (++count > 5000) throw Error("Limit: 5,000 outlines including folders")
			const name = node.getAttribute("text")?.trim() || node.getAttribute("title")?.trim()
			const url = node.getAttribute("xmlUrl")?.trim()
			if (node.tagName !== "outline") {
				skipped.push(`Unsupported element: ${node.tagName}`)
				continue
			}
			if (url && /^https?:\/\//i.test(url) && URL.canParse(url)) {
				const entry = feeds.get(url) ?? { name: name || url, url, tags: [], status: "ready" }
				entry.tags = [...new Set([...entry.tags, ...folders])]
				feeds.set(url, entry)
			} else if (url || !node.childElementCount || !name) {
				const reason = url
					? "expected a valid HTTP or HTTPS feed URL"
					: node.childElementCount
						? "missing folder name"
						: "missing feed URL"
				skipped.push(`${name || url || "Unnamed"}: ${reason}`)
			}
			if (node.childElementCount) visit(node, name && !url ? [...folders, name] : folders, depth + 1)
		}
	}
	visit(bodies[0], [])
	if (!count) throw Error("No outlines found")
	return { entries: [...feeds.values()], skipped }
}

export function exportOpml(feeds: { name: string; url: string | null; tags: string[] }[]) {
	const doc = document.implementation.createDocument(null, "opml")
	doc.documentElement.setAttribute("version", "2.0")
	const head = doc.createElement("head")
	const title = doc.createElement("title")
	title.textContent = "Syndicator subscriptions"
	head.append(title)
	const body = doc.createElement("body")
	doc.documentElement.append(head, body)
	const folders = new Map<string, Element>()
	function outline(parent: Element, text: string) {
		const node = doc.createElement("outline")
		node.setAttribute("text", text)
		parent.append(node)
		return node
	}
	for (const feed of feeds) {
		if (feed.url === null) continue
		for (const tag of feed.tags.length ? feed.tags : [""]) {
			if (tag && !folders.has(tag)) folders.set(tag, outline(body, tag))
			const node = outline(folders.get(tag) ?? body, feed.name)
			node.setAttribute("type", "rss")
			node.setAttribute("xmlUrl", feed.url)
		}
	}
	return '<?xml version="1.0" encoding="UTF-8"?>\n' + new XMLSerializer().serializeToString(doc)
}
