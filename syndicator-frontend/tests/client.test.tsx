import { prepareArticle } from "../src/components/ArticleContent"
// @vitest-environment jsdom
import React from "react"
import { SessionContext } from "../src/lib/auth"
import { expect, test, vi } from "vitest"
import { renderToStaticMarkup } from "react-dom/server"
import { matchRoutes, MemoryRouter } from "react-router-dom"
import { Form } from "antd"
import { routes } from "../src/router"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { ArticleNotice } from "../src/hooks/useReaderEvents"
import { FeedForm } from "../src/components/feedEditor/FeedForm"
import { FeedItem, SignInPage, onSyncResult } from "../src/components"
import { signIn } from "../src/components/SignInPage.module.css"
import type { FeedCreate } from "../src/models"

vi.mock("hooks", () => ({
	useToken: () => [undefined],
	useTags: () => ({ data: [{ id: 1, name: "News", color: "#fff" }] })
}))

const result = { feedId: 1, syncTime: "2026-01-01", status: false }
test("successful sync has no error", () => {
	expect(onSyncResult({ ...result, status: true })).toBeUndefined()
})
test("failed sync explains the failure", () => {
	expect(onSyncResult({ ...result, error: "Timeout" })).toBe("Timeout")
})
test.each([null, undefined, "", "  "])("failed sync still reports an error for %s", (error) => {
	expect(onSyncResult({ ...result, error })).toBe("Feed synchronization failed")
})

test("article keeps formatting without active markup", () => {
	const content = '<p>Hello <strong>reader</strong></p><script>alert(1)</script><img onerror="alert(2)">'
	const html = renderToStaticMarkup(
		<FeedItem
			item={{
				content,
				title: "Sample",
				metadata: null,
				author: null,
				link: null,
				itemId: 1,
				feedId: 1,
				datetime: new Date(),
				updateTime: new Date(),
				unread: true,
				starred: false
			}}
		/>
	)
	const { fragment } = prepareArticle(content, false)
	expect(fragment.querySelector("p")?.outerHTML).toBe("<p>Hello <strong>reader</strong></p>")
	expect(fragment.querySelector("script,[onerror]")).toBeNull()
	expect(html).toContain("<iframe")
	expect(html).not.toMatch(/allow-scripts|onerror|alert|Hello/)
})

test("sign-in and editor routes render with CSS modules", () => {
	expect(renderToStaticMarkup(<SignInPage />)).toContain("Sign in")
	expect(matchRoutes(routes, "/feed/edit")?.at(-1)?.route.path).toBe("feed/edit")
	expect(matchRoutes(routes, "/feed/42")?.at(-1)?.params.id).toBe("42")
	expect(renderToStaticMarkup(<SignInPage />)).toContain(signIn)
	function Editor() {
		const [form] = Form.useForm<FeedCreate>()
		return <FeedForm mode="compact" form={form} />
	}
	expect(renderToStaticMarkup(<Editor />)).toContain("Tags")
})

test("configured providers prepare sign-in without exposing the csrf token in markup", () => {
	const html = renderToStaticMarkup(
		<SessionContext.Provider
			value={{
				csrf: "fixture-token",
				administrator: false,
				identities: [],
				providers: [
					{ id: "Google", settings: { clientId: "google" } },
					{ id: "Microsoft", settings: { clientId: "microsoft" } }
				]
			}}
		>
			<SignInPage />
		</SessionContext.Provider>
	)
	expect(html).not.toContain("fixture-token")
	expect(html).toContain("Preparing Google")
	expect(html).toContain("Preparing Microsoft")
})

test("article notifications link to the exact article and grouped arrivals also offer unread", () => {
	function render(count: number, title = "") {
		const client = new QueryClient()
		client.setQueryData(["article-notice", 172], { title, feedName: "Engineering" })
		return renderToStaticMarkup(
			<QueryClientProvider client={client}>
				<MemoryRouter>
					<ArticleNotice itemId={172} count={count} dismiss={() => {}} />
				</MemoryRouter>
			</QueryClientProvider>
		)
	}
	const single = render(1, "Build <complete>")
	expect(single).toContain('href="/articles/172"')
	expect(single).toContain("Build &lt;complete&gt;")
	expect(single).toContain("Engineering")
	expect(render(1, "  ")).toContain("Open new article")
	expect(render(20)).not.toContain("Engineering")
	expect(matchRoutes(routes, "/articles/172")?.at(-1)?.params.itemId).toBe("172")
	expect(render(20)).toContain('href="/articles/172"')
	expect(render(20)).toContain('href="/unread"')
})

test("publisher categories and safe enclosures render without exposing non-web links", () => {
	const file = { title: "Episode", mimeType: "audio/mpeg", size: 80, durationSeconds: 120 }
	const html = renderToStaticMarkup(
		<FeedItem
			item={{
				content: null,
				title: "Sample",
				author: null,
				link: null,
				itemId: 1,
				feedId: 1,
				datetime: new Date(),
				updateTime: new Date(),
				unread: true,
				starred: false,
				metadata: {
					episode: 3,
					season: 1,
					explicit: true,
					episodeType: "full",
					authors: [],
					categories: ["Tech", "News"],
					thumbnail: null,
					rights: null,
					comments: "javascript:alert()",
					attachments: [
						{ ...file, url: "https://example.org/show.mp3" },
						{ ...file, url: "javascript:alert()" }
					]
				}
			}}
		/>
	)
	expect(html).toContain("Tech · News")
	expect(html).toContain("Season 1 · Episode 3 · Explicit")
	expect(html).toContain("2:00")
	expect(html).toContain('href="https://example.org/show.mp3"')
	expect(html).not.toMatch(/javascript|alert|empty/)
})
