import type { Messages } from '../types';

export const trees: Messages['trees'] = {
  categories: {
    title: 'Categorías',
    intro:
      'Cada movimiento tiene una categoría, así que los totales nunca lo cuentan dos veces. Una categoría puede tener tantos niveles por debajo como necesites.',
    newItem: 'Nueva categoría',
    newBelow: (name) => `Nueva categoría dentro de ${name}`,
    mergeNote:
      'Sus movimientos, subcategorías y reglas pasan a la categoría que elijas, y esta se archiva. Una fusión no se puede deshacer en bloque.'
  },
  tags: {
    title: 'Etiquetas',
    intro:
      'Un movimiento puede llevar tantas etiquetas como quieras, de distintas categorías (por ejemplo «Deducible» o «Vacaciones 2026»).',
    newItem: 'Nueva etiqueta',
    newBelow: (name) => `Nueva etiqueta dentro de ${name}`,
    mergeNote:
      'Sus movimientos, subetiquetas y reglas pasan a la etiqueta que elijas, y esta se archiva. Una fusión no se puede deshacer en bloque.'
  },
  list: {
    showArchived: 'Mostrar archivadas',
    expand: 'Expandir',
    collapse: 'Contraer',
    inherited: ' (heredada)',
    builtIn: 'Integrada',
    totalHint:
      'Movimientos contabilizados directamente en ella, no en lo que cuelga de ella. Los pendientes no cuentan.',
    movementCount: (n) => (n === 1 ? '1 movimiento' : `${n} movimientos`),
    addBelow: 'Añadir debajo',
    rename: 'Renombrar',
    style: 'Estilo',
    moveTo: 'Mover a…',
    mergeInto: 'Fusionar en…',
    archive: 'Archivar',
    restore: 'Restaurar'
  },
  nature: {
    Fixed: 'Fija',
    Essential: 'Esencial',
    Discretionary: 'Discrecional',
    Variable: 'Variable (según ingresos)'
  },
  dialog: {
    rename: (name) => `Renombrar ${name}`,
    move: (name) => `Mover ${name} a…`,
    merge: (name) => `Fusionar ${name} en…`,
    style: (name) => `Estilo de ${name}`,
    merged: 'Fusión completada',
    mergedBody: 'Los movimientos se han movido. Esto es lo que ha cambiado:',
    name: 'Nombre',
    nameTip: 'Consejo: «Hogar/Impuestos» crea los dos niveles si no existen.',
    newParent: 'Nuevo elemento superior',
    topLevel: '(primer nivel)',
    moveNote: 'Todo lo que cuelga de ella se mueve también.',
    mergeInto: 'Fusionar en',
    choose: 'Elige…',
    avoidable: '¿Cuánto se puede evitar?',
    sameAsParent: 'Igual que la superior',
    colour: 'Color',
    noColour: 'Sin color',
    save: 'Guardar',
    mergeAction: 'Fusionar',
    cancel: 'Cancelar'
  },
  node: {
    nodeFallback: 'Nodo',
    thisNode: 'Este nodo',
    evolution: 'Evolución',
    granularity: 'Granularidad',
    byMonth: 'Por mes',
    byYear: 'Por año',
    currency: 'Moneda',
    lastMonths: (n) => `Últimos ${n} meses`,
    noMovements: 'Todavía no hay movimientos en este nodo.',
    noBooked: (withHolder) =>
      `Todavía no hay movimientos contabilizados en este nodo${withHolder ? ' y titular' : ''}.`,
    overlapNote: 'Un movimiento puede llevar varias etiquetas, así que las partes pueden sumar más que el total.',
    chartTitle: (name, yearly) => `${name} por ${yearly ? 'año' : 'mes'}`,
    summary: (name, income, amount, period, change, yearly) =>
      `${income ? 'Ingresos' : 'Gastos'} de ${name}: ${amount} en ${period}${
        change ? `, ${change} respecto ${yearly ? 'al año anterior' : 'al mismo mes del año anterior'}` : ''
      }.`,
    tableCaption: (path, yearly, currency) => `${path} por ${yearly ? 'año' : 'mes'}, en ${currency}`,
    colYear: 'Año',
    colMonth: 'Mes',
    colTotal: 'Total',
    colVsYear: 'frente al año anterior',
    colVsMonth: 'frente a un año antes',
    onThisNode: 'En este nodo',
    uncategorised: 'Sin categoría',
    colMovements: 'Movimientos',
    see: 'Ver',
    partialTitle: 'Parcial: el historial todavía no cubre todo el periodo',
    footnote: (income) =>
      `* Parcial: el historial no cubre todo el periodo (o sigue en curso), así que no se compara. Los importes son ${income ? 'ingresos' : 'dinero que sale'}, mostrados en positivo.`,
    totalForPeriod: 'Total del periodo',
    totalFor: (label) => `Total de ${label}`,
    pendingNotCounted: 'Pendiente, no incluido arriba:',
    overlapCount: (n) =>
      `${n} ${n === 1 ? 'movimiento lleva' : 'movimientos llevan'} más de una de estas etiquetas, así que las partes suman más que el total.`,
    breakdownCaption: 'Desglose del total por elemento inferior',
    directlyOnThis: 'Directamente en este nodo',
    openInExplorer: 'Abrir en el explorador'
  },
  chart: {
    partialSuffix: ' (parcial)',
    total: 'Total',
    directlyOn: (name) => `Directamente en ${name}`,
    uncategorised: 'Sin categoría',
    partialLegend: '* periodo parcial (atenuado)'
  }
};
