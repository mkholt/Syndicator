import React from "react"
import { SessionContext } from "lib/auth"
import { duration } from "lib/media"

// Keep publisher URLs (including signed query strings) out of browser storage.
function progressKey(user: string, item: number, url: string) {
	let hash = 2166136261
	for (let i = 0; i < url.length; i++) hash = Math.imul(hash ^ url.charCodeAt(i), 16777619)
	return `syndicator:playback:${user}:${item}:${hash >>> 0}`
}

function savedPosition(key: string | null) {
	if (!key) return 0
	try {
		const time = Number(localStorage.getItem(key))
		return Number.isFinite(time) && time > 0 ? time : 0
	} catch {
		return 0
	}
}

type Props = { kind: "audio" | "video"; itemId: number; url: string; title: string; poster?: string }

export function MediaPlayer({ kind, itemId, url, title, poster }: Props) {
	const { userId } = React.useContext(SessionContext)
	const key = userId ? progressKey(userId, itemId, url) : null
	const ref = React.useRef<HTMLMediaElement>(null)
	const [resume, setResume] = React.useState(() => savedPosition(key))
	const [failed, setFailed] = React.useState(false)

	React.useLayoutEffect(() => {
		const player = ref.current!
		let loaded = false
		let lastWrite = 0
		function restore() {
			const time = savedPosition(key)
			if (time && Number.isFinite(player.duration) && time < player.duration) {
				player.currentTime = time
			}
			loaded = true
			setResume(0)
		}
		function save() {
			// Opening an article without loading the media must not erase its bookmark.
			if (!key || !loaded || !Number.isFinite(player.duration)) return
			const time = player.currentTime
			try {
				if (player.ended || time <= 0 || time >= player.duration) localStorage.removeItem(key)
				else localStorage.setItem(key, String(time))
			} catch {
				/* Playback still works when storage is blocked or full. */
			}
			lastWrite = Date.now()
		}
		function checkpoint() {
			if (Date.now() - lastWrite >= 5000) save()
		}
		player.addEventListener("loadedmetadata", restore)
		player.addEventListener("timeupdate", checkpoint)
		player.addEventListener("pause", save)
		player.addEventListener("seeked", save)
		player.addEventListener("ended", save)
		window.addEventListener("pagehide", save)
		return () => {
			player.removeEventListener("loadedmetadata", restore)
			player.removeEventListener("timeupdate", checkpoint)
			player.removeEventListener("pause", save)
			player.removeEventListener("seeked", save)
			player.removeEventListener("ended", save)
			window.removeEventListener("pagehide", save)
			save()
			if (!player.paused) player.pause()
		}
	}, [key])

	const props = {
		src: url,
		controls: true,
		preload: "none",
		"aria-label": title,
		onError: () => setFailed(true),
		onPlaying: () => setFailed(false),
		// Native seek and volume keys should not navigate to a different article.
		onKeyDown: (event: React.KeyboardEvent) => event.stopPropagation()
	}
	return (
		<>
			{kind === "video" ? (
				<video {...props} ref={ref as React.Ref<HTMLVideoElement>} playsInline poster={poster} />
			) : (
				<audio {...props} ref={ref as React.Ref<HTMLAudioElement>} />
			)}
			{failed ? (
				<small role="status">Playback unavailable. Open the file below.</small>
			) : (
				resume > 0 && <small>Resume at {duration(resume)}</small>
			)}
		</>
	)
}
