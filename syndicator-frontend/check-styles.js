import { globSync, readFileSync } from "node:fs"
import { JSDOM } from "jsdom"

// ESLint handles JSX and DOM APIs. Parse static entry points and assets separately.
for (const file of globSync(["*.html", "{src,public}/**/*.{svg,html,css}"])) {
	if (file.endsWith(".css")) {
		if (!file.endsWith(".module.css")) throw Error(`${file}: expected a CSS module`)
		continue
	}
	const contentType = file.endsWith(".svg") ? "image/svg+xml" : "text/html"
	const { window } = new JSDOM(readFileSync(file, "utf8"), { contentType })
	if (window.document.querySelector("style, [style]")) throw Error(`${file}: use CSS modules instead of inline styles`)
	window.close()
}
