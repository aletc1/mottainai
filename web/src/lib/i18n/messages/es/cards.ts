import type { Messages } from '../types';

export const cards: Messages['cards'] = {
  holds: (n, from, to) => `${n === 1 ? '1 movimiento' : `${n} movimientos`}, del ${from} al ${to}.`,
  empty: 'Todavía no se ha importado ningún extracto.',
  fromFiles: 'Importada desde ficheros',
  open: 'Tarjeta',
  billed: 'Recibo de tarjeta, no cuenta',
  billedTo: (card) =>
    `Este cargo paga el recibo de ${card}. No está en ningún total: cuentan los movimientos de la tarjeta.`,
  attention: {
    noDetail: (card) => `${card}: el último recibo no tiene movimientos de la tarjeta. Sube su extracto.`,
    differs: (card) => `${card}: el último recibo no cuadra con los movimientos de la tarjeta`,
    action: 'Abrir la tarjeta'
  },
  add: {
    button: 'Añadir una tarjeta de crédito',
    title: 'Añadir una tarjeta de crédito',
    description:
      'Para una tarjeta cuyos movimientos descargas del banco en una hoja de cálculo. Su recibo en la cuenta deja de contar y cuentan sus compras. Una tarjeta de débito no lo necesita: sus compras ya están en la cuenta.',
    account: 'Cuenta que paga el recibo',
    name: 'Nombre de la tarjeta',
    text: 'Texto del recibo en la cuenta',
    textHint: 'Una parte del concepto del cargo, por ejemplo MASTERCARD.',
    create: 'Crear tarjeta'
  },
  import: {
    title: 'Importar un extracto',
    description: 'Los ficheros pueden solaparse: un movimiento ya importado no se añade otra vez.',
    file: 'Fichero del extracto',
    hint: 'Exportación de tarjeta de CaixaBank (.xls o .xlsx). El fichero se lee y no se guarda.',
    preview: 'Previsualizar',
    recheck: 'Previsualizar con estas fechas',
    confirm: 'Importar',
    summary: (added, present, skipped) =>
      `${added} nuevos · ${present} ya importados · ${skipped} anteriores a la fecha inicial`,
    saved: (added) => (added === 1 ? '1 movimiento importado.' : `${added} movimientos importados.`),
    range: (from, to) => `del ${from} al ${to}`,
    totals: (purchases, refunds) => `compras ${purchases}, devoluciones ${refunds}`,
    noBill:
      'Ningún cargo de la cuenta que paga contiene el texto del recibo de la tarjeta, así que estas compras contarían además del recibo. Revisa el texto en los ajustes de la tarjeta, salvo que la tarjeta todavía no se haya cobrado.',
    doesNotFit:
      'Ningún recibo de la cuenta cuadra con estos movimientos. Comprueba que el fichero sea de esta tarjeta.',
    purchasesFrom: 'Tomar compras desde',
    ignoredFrom: 'Dejar de contar recibos desde',
    datesHint:
      'Los recibos cargados desde la segunda fecha dejan de contar. Las compras anteriores a la primera fecha no se importan, porque el recibo que las pagó sigue contando.'
  },
  charges: {
    title: 'Recibos que no cuentan',
    description: 'Cada cargo en la cuenta y los movimientos de la tarjeta que lo explican.',
    none: 'Todavía ningún recibo ha dejado de contar.',
    date: 'Cargado el',
    charged: 'Recibo',
    purchases: 'Movimientos',
    result: 'Comprobación',
    matched: 'Cuadra',
    noDetail: 'Sin movimientos subidos',
    differs: (difference) => `Difiere en ${difference}`
  },
  settings: {
    title: 'Ajustes de la tarjeta',
    save: 'Guardar',
    delete: 'Borrar tarjeta',
    deleteConfirm: 'Borrar la tarjeta y sus movimientos',
    deleteNote: 'Se borran sus movimientos y sus recibos vuelven a contar.'
  }
};
