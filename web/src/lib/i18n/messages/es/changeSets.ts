import type { Messages } from '../types';

export const changeSets: Messages['changeSets'] = {
  title: 'Historial de cambios',
  intro:
    'Aquí queda registrado cada cambio de categorías, etiquetas o tipos, con cómo estaba antes. Los borradores caducan a los 15 minutos si nadie los aplica.',
  empty: 'Todavía no se ha cambiado nada en bloque.',
  previous: 'Anterior',
  next: 'Siguiente',
  page: (page, pages) => `Página ${page} de ${pages}`,
  movements: (n) => (n === 1 ? '1 movimiento' : `${n} movimientos`),
  kind: {
    RuleApply: 'Regla aplicada al historial',
    RulesApplyAll: 'Todas las reglas ejecutadas',
    Reclassify: 'Cambio en bloque',
    Manual: 'Cambio manual',
    PostSync: 'Tras una sincronización',
    Merge: 'Fusión'
  },
  status: {
    Draft: 'Borrador',
    Applied: 'Aplicado',
    Undone: 'Deshecho',
    Expired: 'Caducado'
  },
  origin: {
    Ui: 'Aplicación web',
    Mcp: 'Claude (MCP)',
    System: 'Sistema'
  },
  outcome: {
    Pending: 'Pendiente',
    Applied: 'Aplicado',
    Skipped: 'Omitido',
    Undone: 'Deshecho',
    UndoSkipped: 'Deshacer omitido'
  },
  movementTypes: {
    Income: 'Ingreso',
    Expense: 'Gasto',
    InternalTransfer: 'Transferencia interna',
    Refund: 'Devolución',
    Saving: 'Ahorro',
    DebtPayment: 'Pago de deuda',
    Unknown: 'Desconocido'
  },
  panel: {
    uncategorised: 'Sin categoría',
    removedCategory: 'Categoría eliminada',
    draft: (expires) => `Esto es un borrador: todavía no ha cambiado nada. Caduca ${expires ?? 'pronto'}.`,
    expired: 'Este borrador ha caducado. Propón el cambio de nuevo para aplicarlo.',
    mergeNote:
      'Una fusión no se puede deshacer en conjunto: si fue un error, devuelve los movimientos a mano a su sitio.',
    categoryColumn: (currency) => `Categoría (${currency})`,
    before: 'Antes',
    after: 'Después',
    summary: (added, removed, types) =>
      `${added === 1 ? '1 etiqueta añadida' : `${added} etiquetas añadidas`}, ${
        removed === 1 ? '1 quitada' : `${removed} quitadas`
      }, ${types === 1 ? '1 tipo de movimiento cambiado' : `${types} tipos de movimiento cambiados`}.`,
    skipped: (n) => (n === 1 ? 'Se omitió 1 movimiento' : `Se omitieron ${n} movimientos`),
    skippedNote: (reasons) => `Alguien o algo los cambió mientras tanto, así que se han dejado como están: ${reasons}.`,
    skippedReason: {
      'changed-since-draft': 'cambiados después de crear el borrador',
      'changed-since-apply': 'cambiados después de aplicar el cambio'
    },
    date: 'Fecha',
    amount: 'Importe',
    movement: 'Movimiento',
    beforeAfter: 'Antes → después',
    result: 'Resultado',
    apply: (n) => (n === 1 ? 'Aplicar 1 cambio' : `Aplicar ${n} cambios`),
    undo: 'Deshacer'
  }
};
