/**
 * This is a TypeGen auto-generated file.
 * Any changes made to this file can be lost when this file is regenerated.
 */

import { TagFeed } from "./tag-feed";
import { SyncStatus } from "./sync-status";

export interface Feed extends TagFeed {
	url: string | null;
	rootLink: string | null;
	disabled: boolean;
	hasIcon: boolean;
	itemCount: number;
	unreadCount: number;
	starredCount: number;
	tags: string[];
	status: SyncStatus | null;
}
