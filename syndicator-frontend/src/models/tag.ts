import { TagFeed } from "./tagFeed"

export interface Tag {
	id: number
	name: string
	color: string
	feeds: TagFeed[]
}