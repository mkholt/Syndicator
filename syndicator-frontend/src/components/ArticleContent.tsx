import React from "react"
import DOMPurify from "dompurify"
import { webUrl } from "lib/media"
import css from "./Article.module.css?inline"
import { frame } from "./FeedItem.module.css"

const tags =
	"a abbr article aside b blockquote br caption cite code dd del div dl dt em figcaption figure h1 h2 h3 h4 h5 h6 hr i img ins kbd li main mark ol p pre q s samp section small span strong sub sup table tbody td tfoot th thead time tr u ul var wbr".split(
		" "
	)

export function imageUrl(url?: string | null): url is string {
	return !!url && /^https:\/\//i.test(url) && URL.canParse(url)
}

export function prepareArticle(content: string, images: boolean) {
	const fragment =
		DOMPurify.sanitize(content, {
			RETURN_DOM_FRAGMENT: true,
			ALLOWED_TAGS: tags,
			ALLOWED_ATTR: ["href", "src", "alt", "title", "lang", "dir"],
			ALLOW_DATA_ATTR: false,
			ALLOW_ARIA_ATTR: false
		}) ?? document.createDocumentFragment()
	let hasImages = false
	for (const node of fragment.querySelectorAll("[href],[src]")) {
		const href = node.getAttribute("href")
		if (node.localName === "a" && webUrl(href) && URL.canParse(href)) {
			node.setAttribute("rel", "noopener noreferrer")
			node.setAttribute("target", "_blank")
		} else node.removeAttribute("href")
		if (node.localName === "img" && imageUrl(node.getAttribute("src"))) {
			hasImages = true
			if (!images) node.replaceWith(node.getAttribute("alt") ?? "")
			else node.setAttribute("referrerpolicy", "no-referrer")
		} else node.removeAttribute("src")
	}
	return { fragment, hasImages }
}

function observe(frame: HTMLIFrameElement, doc: Document) {
	const article = frame.closest("article")!
	const shell = article.closest("[data-night]")!
	const sync = () => {
		const theme = getComputedStyle(article)
		const sheet = doc.styleSheets[0]
		const rule = `body {
            font-family: ${theme.fontFamily};
            font-size: ${theme.fontSize};
            line-height: ${theme.getPropertyValue("--article-leading")};
            color: ${theme.color};
            color-scheme: ${theme.colorScheme};
            --ant-motion-duration-mid: ${theme.getPropertyValue("--ant-motion-duration-mid")};
        }`
		sheet.insertRule(rule, 0)
	}
	sync()
	const theme = new MutationObserver(() => {
		doc.styleSheets[0].deleteRule(0)
		sync()
	})
	theme.observe(shell, { attributes: true, attributeFilter: ["data-night", "data-size"] })
	const resize = () => {
		frame.height = String(Math.ceil(doc.body.getBoundingClientRect().height))
	}
	const observer = new ResizeObserver(resize)
	observer.observe(doc.body)
	resize()
	// Keyboard events do not bubble across documents. Forward only reader shortcuts.
	const forward = (e: KeyboardEvent) => {
		if (!e.isTrusted || e.ctrlKey || e.altKey || e.metaKey || !/^(?:[jkrsmvt?]|ArrowLeft|ArrowRight)$/i.test(e.key))
			return
		article.dispatchEvent(
			new KeyboardEvent(e.type, { key: e.key, code: e.code, shiftKey: e.shiftKey, repeat: e.repeat, bubbles: true })
		)
	}
	doc.addEventListener("keydown", forward)
	doc.addEventListener("keyup", forward)
	return () => {
		doc.styleSheets[0]?.deleteRule(0)
		observer.disconnect()
		theme.disconnect()
		doc.removeEventListener("keydown", forward)
		doc.removeEventListener("keyup", forward)
	}
}

export function ArticleContent({ fragment, images }: { fragment: DocumentFragment; images: boolean }) {
	const ref = React.useRef<HTMLIFrameElement>(null)
	const [doc, setDoc] = React.useState<Document>()
	React.useLayoutEffect(() => {
		if (!doc) return
		const fade = (event: Event) => {
			const target = event.target as HTMLElement
			if (target.localName === "img") target.dataset.loaded = ""
		}
		doc.addEventListener("load", fade, true)
		doc.body.replaceChildren(doc.importNode(fragment, true))
		const stop = observe(ref.current!, doc)
		return () => {
			stop()
			doc.removeEventListener("load", fade, true)
		}
	}, [doc, fragment])
	// Only the reader can run code. Same-origin lets it size the frame and import
	// sanitized nodes without reparsing markup. Never grant allow-scripts here.
	const [nonce] = React.useState(() => btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(16)))))
	const policy = `default-src 'none'; script-src 'none'; style-src 'nonce-${nonce}'; img-src ${images ? "https:" : "'none'"}; base-uri 'none'; form-action 'none'`
	return (
		<iframe
			ref={ref}
			className={frame}
			title="Article content"
			sandbox="allow-same-origin allow-popups allow-popups-to-escape-sandbox"
			referrerPolicy="no-referrer"
			srcDoc={`<!doctype html><meta http-equiv="Content-Security-Policy" content="${policy}"><meta name="referrer" content="no-referrer"><style nonce="${nonce}">${css}</style><body>`}
			onLoad={(event) => setDoc(event.currentTarget.contentDocument ?? undefined)}
		/>
	)
}
