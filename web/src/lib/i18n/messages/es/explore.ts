import type { Messages } from '../types';

export const explore: Messages['explore'] = {
  title: 'Explorar',
  whatToExplore: 'Qué explorar',
  categories: 'Categorías',
  tags: 'Etiquetas',
  direction: 'Sentido',
  spending: 'Gastos',
  income: 'Ingresos',
  view: 'Vista',
  bars: 'Barras',
  treemap: 'Mapa de árbol',
  currency: 'Moneda',
  breadcrumb: 'Ruta de navegación',
  allCategories: 'Todas las categorías',
  allTags: 'Todas las etiquetas',
  uncategorised: 'Sin categoría',
  directlyOn: (name) => `Directamente en ${name}`,
  noMovementsInPeriod: 'No hay movimientos en este periodo.',
  nothingInView: 'No hay nada en esta vista para el periodo.',
  movementCount: (n) => (n === 1 ? '1 movimiento' : `${n} movimientos`),
  seeEvolution: (name) => `Ver cómo evoluciona ${name} con el tiempo`,
  seeMovements: 'Ver los movimientos',
  internalNote: 'La lista incluye también transferencias internas y ahorro, que las cifras no cuentan.',
  natureTitle: 'Fijos, esenciales, discrecionales y variables',
  onlyNature: (label: string) => `Solo el gasto marcado como: ${label}`,
  clearNature: 'Ver todo el gasto',
  natureHint: 'Marca una parte para ver solo las categorías que la forman y cómo se reparte entre ellas.',
  ofParent: (name: string) => `de ${name}`,
  ofWhole: (share: string) => `${share} del total`,
  shareOfAll: (share: string, total: string, direction: 'spend' | 'income') =>
    `${share} de todos los ${direction === 'spend' ? 'gastos' : 'ingresos'} (${total})`,
  natureShare: (share: string, total: string) => `${share} de todo el gasto (${total})`,
  refundNote: 'devolución: reduce el gasto',
  savingsNote: (amount) => `${amount} destinados a ahorro e inversión (no cuentan como gasto).`,
  pendingNote: (count, amount) =>
    `${count} ${count === 1 ? 'movimiento pendiente' : 'movimientos pendientes'} · ${amount} sin contar todavía.`,
  holderNote:
    'Los totales de una persona son su parte de cada cuenta; las cuentas conjuntas aparecen completas en los movimientos.',
  tagView: {
    overlapAlert:
      'Un movimiento puede llevar varias etiquetas, así que los totales de las etiquetas pueden solaparse: no los sumes.',
    overlapCount: (n) =>
      `${n} ${n === 1 ? 'movimiento lleva' : 'movimientos llevan'} más de una de estas etiquetas, así que las partes suman más que el total.`,
    netTotal: 'Total neto (dinero que entra menos dinero que sale)',
    moneyOut: 'dinero que sale',
    moneyIn: 'dinero que entra',
    noTagged: 'No hay movimientos con etiquetas en este periodo.'
  },
  leaf: {
    movements: 'Movimientos',
    seeAll: (n) => `Ver los ${n} movimientos`,
    openInList: 'Abrir en la lista de movimientos'
  },
  treemapFigure: {
    biggest: (name, share, total) => `${name} es la parte más grande: ${share} de ${total}.`,
    nothing: 'No hay nada que mostrar en este nivel.',
    caption: (title, currency) => `${title}, en ${currency}`,
    category: 'Categoría',
    tag: 'Etiqueta',
    amount: 'Importe',
    share: 'Porcentaje',
    ofTotal: 'Del total'
  },
  chips: {
    category: (path) => `Categoría: ${path} (y sus subcategorías)`,
    uncategorised: 'Sin categoría',
    tag: (path) => `Etiqueta: ${path} (y sus subetiquetas)`,
    joint: 'Cuentas conjuntas',
    holder: (who) => `Titular: ${who}`,
    me: 'Yo',
    aMember: 'un miembro',
    period: (from, to) => `Periodo: ${from} – ${to}`,
    status: (status) => `Estado: ${status}`,
    statuses: { Booked: 'Contabilizado', Pending: 'Pendiente', Superseded: 'Sustituido', Cancelled: 'Cancelado' },
    moneyOut: 'Dinero que sale',
    moneyIn: 'Dinero que entra',
    nature: (label: string) => `Gastos: ${label}`,
    text: (q) => `Texto: «${q}»`
  }
};
