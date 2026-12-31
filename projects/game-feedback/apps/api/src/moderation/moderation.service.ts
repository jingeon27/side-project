import { Inject, Injectable } from '@nestjs/common';
import dayjs from 'dayjs';
import { match } from 'ts-pattern';

import { AnswersService } from '../answers/answers.service';
import { lockActiveUser } from '../auth/account/user-write';
import { requireUser } from '../auth/session/session-access';
import type { SessionRequest } from '../auth/session/session.types';
import { CommentsService } from '../comments/comments.service';
import { ApiError } from '../common/http/api-error';
import { UnitOfWork } from '../database/unit-of-work';
import { PrismaClient } from '../generated/prisma';
import { PostsService } from '../posts/posts.service';
import { type TCreateReportDto } from './report-input.dto';

@Injectable()
export class ModerationService {
  constructor(
    @Inject(PrismaClient) private readonly db: PrismaClient,
    @Inject(UnitOfWork) private readonly transactions: UnitOfWork,
    @Inject(PostsService) private readonly posts: PostsService,
    @Inject(AnswersService) private readonly answers: AnswersService,
    @Inject(CommentsService) private readonly comments: CommentsService,
  ) {}
  async report(req: SessionRequest, input: TCreateReportDto) {
    const u = requireUser(req);
    await match(input.targetType)
      .with('POST', () => this.posts.visiblePost(req, input.targetId))
      .with('ANSWER', () => this.answers.visibleAnswer(req, input.targetId))
      .with('COMMENT', () => this.comments.visibleComment(req, input.targetId))
      .with('USER', async () => {
        if (input.targetId === u.id)
          throw new ApiError(400, 'CANNOT_REPORT_SELF', '자신을 신고할 수 없습니다.');
        if (!(await this.db.user.findUnique({ where: { id: input.targetId, withdrawnAt: null } })))
          throw new ApiError(404, 'USER_NOT_FOUND', '사용자를 찾을 수 없습니다.');
      })
      .exhaustive();
    await this.transactions.run(async (tx) => {
      await lockActiveUser({ client: tx, userId: u.id });
      const { targetType, targetId, reason, detail } = input;
      const target = { reporterId: u.id, targetType, targetId };
      // 같은 대상은 한 건으로 받는다. 검토가 끝난 뒤 다시 신고하면 새 내용으로 다시 연다.
      const reopened = await tx.report.updateMany({
        where: { ...target, status: { not: 'OPEN' } },
        data: { status: 'OPEN', reason, detail: detail ?? null, createdAt: dayjs().toDate() },
      });
      if (reopened.count) return;
      await tx.report.upsert({
        where: { reporterId_targetType_targetId: target },
        update: {},
        create: { reporterId: u.id, ...input },
      });
    });
    return { ok: true };
  }
}
