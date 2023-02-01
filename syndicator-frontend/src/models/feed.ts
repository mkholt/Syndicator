import { Tag } from "models"
import { TagFeed } from "./tagFeed"

export interface Feed extends TagFeed {
	url: string
	unreadCount: number
	starredCount: number
	itemCount: number
	hasIcon: boolean
	tags: Tag[]
}