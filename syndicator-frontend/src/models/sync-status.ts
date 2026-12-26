/**
 * This is a TypeGen auto-generated file.
 * Any changes made to this file can be lost when this file is regenerated.
 */

export interface SyncStatus {
	feedId: number;
	feed: string;
	status: boolean;
	alreadyRunning: boolean;
	itemCount: number | null;
	error: string | null;
	syncTime: Date;
}
