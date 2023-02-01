/**
 * This is a TypeGen auto-generated file.
 * Any changes made to this file can be lost when this file is regenerated.
 */

import { ItemFeed } from "./item-feed"

export interface Item {
	itemId: number;
	datetime: Date;
	updateTime: Date;
	title: string;
	content: string;
	link: string;
	author: string;
	unread: boolean;
	starred: boolean;
	feed: ItemFeed;
}
