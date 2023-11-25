/**
 * This is a TypeGen auto-generated file.
 * Any changes made to this file can be lost when this file is regenerated.
 */

import { TagFeed } from "./tag-feed"
import { BaseTag } from "./base-tag"
import { SyncStatus } from "./sync-status"

export interface Feed extends TagFeed {
	url: string;
	hasIcon: boolean;
	itemCount: number;
	unreadCount: number;
	starredCount: number;
	tags: BaseTag[];
	status: SyncStatus;
}
