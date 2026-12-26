/**
 * This is a TypeGen auto-generated file.
 * Any changes made to this file can be lost when this file is regenerated.
 */

import { Attachment } from "./attachment";

export interface ArticleMetadata {
	authors: string[];
	categories: string[];
	attachments: Attachment[];
	thumbnail: string | null;
	rights: string | null;
	comments: string | null;
	episode: number | null;
	season: number | null;
	explicit: boolean | null;
	episodeType: string | null;
}
