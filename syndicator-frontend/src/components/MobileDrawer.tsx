import React from "react"
import { Drawer } from "antd"

const width = 340

export function MobileDrawer({
	open,
	setOpen,
	disabled,
	children
}: {
	open: boolean
	setOpen: (open: boolean) => void
	disabled: boolean
	children: React.ReactNode
}) {
	const [progress, setProgress] = React.useState<number>()
	React.useEffect(() => {
		if (disabled) return
		let start: Touch | undefined
		let fraction: number | undefined
		function cancel() {
			start = undefined
			fraction = undefined
			setProgress(undefined)
		}
		function begin(e: TouchEvent) {
			if (e.touches.length !== 1) return cancel()
			const touch = e.touches[0]
			const target = e.target as Element
			if (
				open
					? target.closest(".subscriptions-drawer")
					: touch.clientX <= 32 && target.closest(".app-shell") && !target.closest("input, textarea, select")
			) {
				start = touch
			}
		}
		function move(e: TouchEvent) {
			if (!start) return
			const dx = e.touches[0].clientX - start.clientX
			const dy = e.touches[0].clientY - start.clientY
			if (fraction === undefined) {
				if (Math.max(Math.abs(dx), Math.abs(dy)) < 6) return
				if (Math.abs(dy) >= Math.abs(dx) || (open ? dx > 0 : dx < 0)) return cancel()
			}
			if (!e.cancelable) return cancel()
			e.preventDefault()
			const distance = Math.min(width, window.innerWidth * 0.86)
			fraction = Math.max(0, Math.min(1, Number(open) + dx / distance))
			setProgress(fraction)
		}
		function end() {
			if (fraction !== undefined) setOpen(fraction >= 0.5)
			cancel()
		}
		document.addEventListener("touchstart", begin, { passive: true })
		document.addEventListener("touchmove", move, { passive: false })
		document.addEventListener("touchend", end)
		document.addEventListener("touchcancel", cancel)
		return () => {
			document.removeEventListener("touchstart", begin)
			document.removeEventListener("touchmove", move)
			document.removeEventListener("touchend", end)
			document.removeEventListener("touchcancel", cancel)
			cancel()
		}
	}, [open, disabled, setOpen])

	// Override the default leave motion: it always starts from fully open.
	const dragging = progress !== undefined
	const transition = dragging ? "none" : "180ms ease-out"
	const visible = progress ?? Number(open)
	return (
		<Drawer
			rootClassName="subscriptions-drawer"
			aria-label="Subscriptions"
			placement="left"
			size={`min(${width}px, 86vw)`}
			open={open || dragging}
			onClose={() => setOpen(false)}
			styles={{
				body: { padding: 0, overflow: "hidden" },
				wrapper: dragging || !open ? { transform: `translateX(${(visible - 1) * 100}%)`, opacity: 1, transition } : {},
				mask: dragging || !open ? { opacity: visible, transition } : {}
			}}
		>
			{children}
		</Drawer>
	)
}
