CREATE TABLE `game_runs` (
	`token` text PRIMARY KEY NOT NULL,
	`player` text NOT NULL,
	`mode` text NOT NULL,
	`seed` integer NOT NULL,
	`started_at` integer NOT NULL,
	`score` integer,
	`submitted_at` integer
);
--> statement-breakpoint
CREATE INDEX `runs_by_player` ON `game_runs` (`player`,`started_at`);--> statement-breakpoint
CREATE INDEX `runs_by_time` ON `game_runs` (`started_at`);--> statement-breakpoint
CREATE TABLE `player_bests` (
	`player` text NOT NULL,
	`mode` text NOT NULL,
	`score` integer NOT NULL,
	`achieved_at` integer NOT NULL,
	PRIMARY KEY(`player`, `mode`)
);
--> statement-breakpoint
CREATE INDEX `rank_order` ON `player_bests` (`mode`,"score" DESC,`achieved_at`,`player`);