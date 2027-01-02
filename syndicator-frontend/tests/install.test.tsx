// @vitest-environment jsdom
import React from "react"
import { createRoot } from "react-dom/client"
import { flushSync } from "react-dom"
import { expect, test, vi } from "vitest"
import { InstallButton } from "../src/components/InstallButton"

test("installation is offered only while a one-use browser prompt is available", async () => {
	const container = document.createElement("div")
	const root = createRoot(container)
	const prompt = vi.fn(async () => ({ outcome: "dismissed" }))
	const offer = () => Object.assign(new Event("beforeinstallprompt", { cancelable: true }), { prompt })
	try {
		flushSync(() => root.render(<InstallButton />))
		expect(container.querySelector("button")).toBeNull()
		flushSync(() => root.render(null))
		const event = offer()
		window.dispatchEvent(event)
		expect(event.defaultPrevented).toBe(true)
		flushSync(() => root.render(<InstallButton />))
		const button = container.querySelector("button")!
		expect(button.textContent).toContain("Install Syndicator")
		button.click()
		button.click()
		await Promise.resolve()
		expect(prompt).toHaveBeenCalledTimes(1)
		expect(container.querySelector("button")).toBeNull()
		flushSync(() => window.dispatchEvent(offer()))
		expect(container.querySelector("button")).not.toBeNull()
		flushSync(() => window.dispatchEvent(new Event("appinstalled")))
		expect(container.querySelector("button")).toBeNull()
	} finally {
		root.unmount()
	}
})
