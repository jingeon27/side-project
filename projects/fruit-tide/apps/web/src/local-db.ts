import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { DatabaseSync, type StatementSync } from 'node:sqlite';

import type { IDatabase } from './server';

class LocalStatement {
  constructor(
    private readonly statement: StatementSync,
    private readonly params: (string | number)[] = [],
  ) {}

  bind(...params: (string | number)[]) {
    return new LocalStatement(this.statement, params);
  }

  async first<T>() {
    return (this.statement.get(...this.params) as T | undefined) ?? null;
  }

  execute() {
    return { results: this.statement.all(...this.params) };
  }
}

export function localDatabase() {
  const database = new DatabaseSync(':memory:');
  const directory = join(process.cwd(), 'drizzle');
  for (const file of readdirSync(directory)
    .filter((name) => name.endsWith('.sql'))
    .sort()) {
    database.exec(readFileSync(join(directory, file), 'utf8'));
  }
  const db: IDatabase = {
    prepare: (sql) => new LocalStatement(database.prepare(sql)),
    async batch(statements) {
      database.exec('BEGIN');
      try {
        const output = statements.map((statement) => {
          if (!(statement instanceof LocalStatement)) throw new TypeError('Unexpected database statement');
          return statement.execute();
        });
        database.exec('COMMIT');
        return output;
      } catch (error) {
        database.exec('ROLLBACK');
        throw error;
      }
    },
  };
  return { ...db, close: () => database.close() };
}
