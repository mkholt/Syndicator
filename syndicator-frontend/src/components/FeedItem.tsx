import { byline, imageActions, media as mediaClass, players } from "./FeedItem.module.css"
import { ArticleContent, prepareArticle, imageUrl } from "./ArticleContent"
import { useRemoteImages } from "./RemoteImages"
import { LinkOutlined, PictureOutlined, SafetyCertificateOutlined } from "@ant-design/icons"
import { Button, Empty, Space, Typography } from "antd"
import type { Attachment, Item } from "models"
import { duration, fileSize, mediaKind, webUrl } from "lib/media"
import { MediaPlayer } from "./MediaPlayer"
import React from "react"

export type FeedItemProps = {
	item: Item
}

const { Link } = Typography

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
	const { mode, trusted, setTrusted } = useRemoteImages()
	const [once, setOnce] = React.useState(false)
	const canTrust = mode === "ask" || mode === "trusted"
	const images = mode === "always" || (canTrust && trusted.includes(item.feedId)) || (mode === "ask" && once)
	const article = React.useMemo(
		() => (item.content ? prepareArticle(item.content, images) : null),
		[item.content, images]
	)
	const thumbnail = imageUrl(metadata?.thumbnail) ? metadata.thumbnail : undefined
	const artwork = images ? thumbnail : undefined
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
			<p className={byline}>
				<span>
					{item.author && `${item.author} · `}
					{item.datetime.toLocaleString()}
				</span>
				{canTrust && !images && (thumbnail || article?.hasImages) && (
					<span className={imageActions}>
						{mode === "ask" && (
							<Button
								type="link"
								icon={<PictureOutlined />}
								aria-label="Show images for this article only"
								title="Show images for this article only"
								onClick={() => setOnce(true)}
							>
								Show images
							</Button>
						)}
						<Button
							type="link"
							icon={<SafetyCertificateOutlined aria-hidden />}
							title="Always load remote images from this feed in this browser"
							onClick={() => setTrusted((ids) => (ids.includes(item.feedId) ? ids : [...ids, item.feedId]))}
						>
							Always trust this feed
						</Button>
					</span>
				)}
			</p>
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
			{article ? (
				<ArticleContent key={String(images)} images={images} fragment={article.fragment} />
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
