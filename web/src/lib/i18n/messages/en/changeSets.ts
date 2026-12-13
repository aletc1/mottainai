export const changeSets = {
  title: 'Change history',
  intro:
    'Every change of categories, tags or types is recorded here with what it was before. Drafts expire after 15 minutes if nobody applies them.',
  empty: 'Nothing has been changed in bulk yet.',
  previous: 'Previous',
  next: 'Next',
  page: (page: number, pages: number) => `Page ${page} of ${pages}`,
  movements: (n: number) => (n === 1 ? '1 movement' : `${n} movements`),
  kind: {
    RuleApply: 'Rule applied to history',
    RulesApplyAll: 'All rules run',
    Reclassify: 'Bulk change',
    Manual: 'Manual change',
    PostSync: 'After a sync',
    Merge: 'Merge'
  } as Record<string, string>,
  status: {
    Draft: 'Draft',
    Applied: 'Applied',
    Undone: 'Undone',
    Expired: 'Expired'
  } as Record<string, string>,
  origin: {
    Ui: 'Web app',
    Mcp: 'Claude (MCP)',
    System: 'System'
  } as Record<string, string>,
  outcome: {
    Pending: 'Pending',
    Applied: 'Applied',
    Skipped: 'Skipped',
    Undone: 'Undone',
    UndoSkipped: 'Undo skipped'
  } as Record<string, string>,
  movementTypes: {
    Income: 'Income',
    Expense: 'Expense',
    InternalTransfer: 'Internal transfer',
    Refund: 'Refund',
    Saving: 'Saving',
    DebtPayment: 'Debt payment',
    Unknown: 'Unknown'
  } as Record<string, string>,
  panel: {
    uncategorised: 'Uncategorised',
    removedCategory: 'Removed category',
    draft: (expires: string | null) => `This is a draft: nothing has changed yet. It expires ${expires ?? 'soon'}.`,
    expired: 'This draft expired. Propose the change again to apply it.',
    mergeNote: 'A merge cannot be undone as a whole: move the movements back by hand if it was a mistake.',
    categoryColumn: (currency: string) => `Category (${currency})`,
    before: 'Before',
    after: 'After',
    summary: (added: number, removed: number, types: number) =>
      `${added === 1 ? '1 tag' : `${added} tags`} added, ${removed} removed, ${
        types === 1 ? '1 movement type' : `${types} movement types`
      } changed.`,
    skipped: (n: number) => (n === 1 ? '1 movement was skipped' : `${n} movements were skipped`),
    skippedNote: (reasons: string) =>
      `Someone or something changed them in the meantime, so they were left as they are: ${reasons}.`,
    skippedReason: {
      'changed-since-draft': 'changed after the draft was made',
      'changed-since-apply': 'changed after the change was applied'
    } as Record<string, string>,
    date: 'Date',
    amount: 'Amount',
    movement: 'Movement',
    beforeAfter: 'Before → after',
    result: 'Result',
    apply: (n: number) => (n === 1 ? 'Apply 1 change' : `Apply ${n} changes`),
    undo: 'Undo'
  }
};
