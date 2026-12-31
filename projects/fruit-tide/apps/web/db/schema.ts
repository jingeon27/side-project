import { sql } from 'drizzle-orm';
import { index, integer, primaryKey, sqliteTable, text } from 'drizzle-orm/sqlite-core';

export const gameRuns = sqliteTable(
  'game_runs',
  {
    token: text('token').primaryKey().notNull(),
    player: text('player').notNull(),
    mode: text('mode').notNull(),
    seed: integer('seed').notNull(),
    startedAt: integer('started_at').notNull(),
    score: integer('score'),
    submittedAt: integer('submitted_at'),
  },
  (table) => [
    index('runs_by_player').on(table.player, table.startedAt),
    index('runs_by_time').on(table.startedAt),
  ],
);
export const playerBests = sqliteTable(
  'player_bests',
  {
    player: text('player').notNull(),
    mode: text('mode').notNull(),
    score: integer('score').notNull(),
    achievedAt: integer('achieved_at').notNull(),
  },
  (table) => [
    primaryKey({ columns: [table.player, table.mode] }),
    index('rank_order').on(table.mode, sql`"score" DESC`, table.achievedAt, table.player),
  ],
);
