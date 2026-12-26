import type { Attachment } from "models"

export function webUrl(url?: string | null): url is string {
	return !!url && /^https?:\/\//i.test(url)
}

// Some publishers omit the enclosure type or use a generic download type.
export function mediaKind(file: Attachment): "audio" | "video" | null {
	if (!webUrl(file.url)) return null
	const type = file.mimeType?.split(";")[0].trim().toLowerCase()
	if (type?.startsWith("audio/")) return "audio"
	if (type?.startsWith("video/")) return "video"
	if (type && type !== "application/octet-stream" && type !== "application/ogg") return null
	const path = file.url.split(/[?#]/, 1)[0]
	if (/\.(mp3|m4a|aac|flac|ogg|oga|opus|wav|weba)$/i.test(path)) return "audio"
	if (/\.(mp4|m4v|webm|mov|ogv)$/i.test(path)) return "video"
	return null
}

export function fileSize(bytes: number) {
	const units = ["bytes", "KB", "MB", "GB", "TB"]
	let index = 0
	while (bytes >= 1024 && index < units.length - 1) {
		bytes /= 1024
		index++
	}
	return `${bytes.toLocaleString(undefined, { maximumFractionDigits: 1 })} ${bytes === 1 && !index ? "byte" : units[index]}`
}

export function duration(seconds: number) {
	const hours = Math.floor(seconds / 3600)
	const minutes = Math.floor(seconds / 60) % 60
	const pad = (value: number) => String(value).padStart(2, "0")
	return `${hours ? `${hours}:${pad(minutes)}` : minutes}:${pad(Math.floor(seconds % 60))}`
}
