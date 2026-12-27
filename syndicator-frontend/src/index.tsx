import { app } from "./base.module.css"
import React from "react"
import ReactDOM from "react-dom/client"
import { Session, SessionContext } from "lib/auth"
import { createBrowserRouter, RouterProvider } from "react-router-dom"
import { routes } from "./router"
import { SignInPage } from "components"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"

// Use a named class so the production build retains the shared CSS variables.
document.body.classList.add(app)
const root = ReactDOM.createRoot(document.getElementById("root")!)
const errors: Record<string, string> = {
	invite: "Enter a valid, unused invitation code.",
	setup: "The first administrator needs the server setup code.",
	closed: "Registration is closed.",
	pending: "Awaiting administrator approval. Sign in again after approval.",
	denied: "This account is suspended.",
	linked: "That identity already belongs to a different reader."
}

async function start() {
	const response = await fetch("/api/auth/session", { cache: "no-store" })
	if (!response.ok) throw Error("Session unavailable")
	const session: Session = await response.json()
	const error = new URLSearchParams(location.search).get("auth")
	if (error) history.replaceState(null, "", location.pathname)
	const client = new QueryClient({
		defaultOptions: { queries: { retry: 1, networkMode: "always" }, mutations: { networkMode: "always" } }
	})
	root.render(
		<React.StrictMode>
			<SessionContext.Provider value={session}>
				{error && (
					<div role="alert">{Object.hasOwn(errors, error) ? errors[error] : "Sign-in failed. Please try again."}</div>
				)}
				{session.userId ? (
					<QueryClientProvider client={client}>
						<RouterProvider router={createBrowserRouter(routes)} />
					</QueryClientProvider>
				) : (
					<SignInPage />
				)}
			</SessionContext.Provider>
		</React.StrictMode>
	)
}

window.addEventListener("pageshow", (e) => {
	if (e.persisted) location.reload()
})
start().catch(() =>
	root.render(
		<p role="alert">
			Could not load sign-in settings. <button onClick={() => location.reload()}>Retry</button>
		</p>
	)
)

if (import.meta.env.PROD && "serviceWorker" in navigator) {
	navigator.serviceWorker.register("/sw.js").catch((error) => console.warn("Service worker unavailable", error))
}
