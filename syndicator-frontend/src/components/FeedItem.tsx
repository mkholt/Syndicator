import { media as mediaClass, players, loaded } from "./FeedItem.module.css"
import DOMPurify from "dompurify"
import { LinkOutlined } from "@ant-design/icons"
import { Empty, Space, Typography } from "antd"
import type { Attachment, Item } from "models"
import { duration, fileSize, mediaKind, webUrl } from "lib/media"
import { MediaPlayer } from "./MediaPlayer"
import React from "react"

export type FeedItemProps = {
	item: Item
}

const { Link } = Typography

// Images that arrive after the article transition should also appear gently.
function fadeImage({ target }: React.SyntheticEvent) {
	if (target instanceof HTMLImageElement) {
		target.classList.add(loaded)
	}
}

function FileLink({ file }: { file: Attachment }) {
	const kind = mediaKind(file)
	const label = file.title || (kind ? `Open ${kind}` : file.mimeType || file.url)
	return (
		<>
			<Link href={file.url} target="_blank" rel="noopener noreferrer">
				{label}
			</Link>
			{file.size != null && ` · ${fileSize(file.size)}`}
			{file.durationSeconds != null && ` · ${duration(file.durationSeconds)}`}
		</>
	)
}

export const FeedItem = ({ item }: FeedItemProps) => {
	const metadata = item.metadata
	const attachments = metadata?.attachments.filter((file) => webUrl(file.url)) ?? []
	const media = attachments.flatMap((file) => {
		const kind = mediaKind(file)
		return kind ? [{ file, kind }] : []
	})
	const other = attachments.filter((file) => !mediaKind(file))
	const artwork = webUrl(metadata?.thumbnail) ? metadata.thumbnail : undefined
	const hasVideo = media.some((entry) => entry.kind === "video")
	const episode =
		metadata &&
		[
			metadata.season != null && `Season ${metadata.season}`,
			metadata.episode != null && `Episode ${metadata.episode}`,
			metadata.episodeType !== "full" && metadata.episodeType,
			metadata.explicit && "Explicit"
		]
			.filter(Boolean)
			.join(" · ")
	return (
		<>
			{metadata && (
				<div>
					{episode && (
						<p>
							<strong>{episode}</strong>
						</p>
					)}
					{metadata.categories.length > 0 && <p>{metadata.categories.join(" · ")}</p>}
				</div>
			)}
			<div className={mediaClass} data-podcast={media.length > 0 && !hasVideo}>
				{artwork && !hasVideo && <img src={artwork} alt="" loading="lazy" referrerPolicy="no-referrer" />}
				{media.length > 0 && (
					<div className={players}>
						{media.map(({ file, kind }) => (
							<figure key={`${item.itemId}:${file.url}`}>
								<MediaPlayer
									kind={kind}
									itemId={item.itemId}
									url={file.url}
									poster={artwork}
									title={file.title || item.title}
								/>
								<figcaption>
									<FileLink file={file} />
								</figcaption>
							</figure>
						))}
					</div>
				)}
			</div>
			{item.content ? (
				<div
					onLoadCapture={fadeImage}
					dangerouslySetInnerHTML={{
						__html: DOMPurify.sanitize(item.content, {
							USE_PROFILES: { html: true },
							FORBID_ATTR: ["style"],
							FORBID_TAGS: ["style"]
						})
					}}
				/>
			) : (
				!attachments.length && (
					<Space direction="vertical" align="center">
						<Empty description="This post was empty..." />
						{webUrl(item.link) && (
							<Link href={item.link} target="_blank" rel="noopener noreferrer">
								<LinkOutlined /> Visit page
							</Link>
						)}
					</Space>
				)
			)}
			{other.length > 0 && (
				<ul aria-label="Attachments">
					{other.map((file) => (
						<li key={file.url}>
							<FileLink file={file} />
						</li>
					))}
				</ul>
			)}
			{webUrl(metadata?.comments) && (
				<Link href={metadata.comments} target="_blank" rel="noopener noreferrer">
					Comments
				</Link>
			)}
			{metadata?.rights && (
				<p>
					<small>{metadata.rights}</small>
				</p>
			)}
		</>
	)
}
