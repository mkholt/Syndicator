// Keep authenticated responses network-only. Provide a retry page for offline launches.
self.addEventListener("fetch", (event) => {
	const { request } = event
	const url = new URL(request.url)
	if (
		request.mode !== "navigate" ||
		request.method !== "GET" ||
		url.origin !== self.location.origin ||
		url.pathname.startsWith("/api/") ||
		url.pathname === "/microsoft.html"
	)
		return

	event.respondWith(
		fetch(request).catch(
			() =>
				new Response(
					`<!doctype html>
    <html lang="en"><meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Syndicator</title><h1>Syndicator</h1>
    <p>Reconnect to load your subscriptions.</p><a href="">Try again</a></html>`,
					{
						headers: { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store" }
					}
				)
		)
	)
})
