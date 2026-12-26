/**
 * This is a TypeGen auto-generated file.
 * Any changes made to this file can be lost when this file is regenerated.
 */

import { ArticleMetadata } from "./article-metadata";

export interface Item {
	itemId: number;
	feedId: number;
	datetime: Date;
	updateTime: Date;
	title: string;
	content: string | null;
	link: string | null;
	author: string | null;
	metadata: ArticleMetadata | null;
	unread: boolean;
	starred: boolean;
}
