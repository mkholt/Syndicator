import React from "react"
import type { Feed } from "models"

export type FeedPageHeaderProps = {
	feed: Feed
}

export const FeedPageHeader = ({ feed }: FeedPageHeaderProps) => {
	return (<>Syndicator: {feed.name}</>)
}