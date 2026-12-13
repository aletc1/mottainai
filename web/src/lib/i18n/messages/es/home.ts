import type { Messages } from '../types';

export const home: Messages['home'] = {
  welcome: 'Te damos la bienvenida',
  loadingSummary: 'Cargando el resumen',
  titleThisMonth: '¿Cómo vamos este mes?',
  titleOther: (label) => `Cómo nos fue · ${label}`,
  dayOf: (day, days) => ` · día ${day} de ${days}`,
  noFamily: {
    title: 'Todavía sin familia',
    link: 'Crea una familia en Administración',
    after: ', como Propietario o invitando a alguien.'
  },
  noMovements: {
    title: 'No hay movimientos en este periodo',
    tryAnother: (start) => `Prueba con otro periodo. El historial empieza el ${start}.`,
    connect: 'Conecta un banco y la primera importación lo rellenará.',
    banks: 'Bancos'
  },
  figuresIn: (currency) => `Cifras en ${currency}`,
  pendingSummary: (n, amount) =>
    `${n} ${n === 1 ? 'movimiento pendiente' : 'movimientos pendientes'} · ${amount} sin contar todavía`,
  seeThem: 'Verlos',
  uncategorisedShare: (share) => `El ${share} de los gastos aún no tiene categoría`,
  classifyIt: 'Clasificarlos',
  topCategories: {
    title: 'Categorías principales',
    noSpending: 'Sin gastos en este periodo.',
    uncategorised: 'Sin categoría',
    total: 'Total',
    other: 'Otras categorías',
    ofUsual: (amount) => `de lo habitual (${amount})`,
    vsUsual: 'frente a lo habitual'
  },
  natureTitle: 'Fijos, esenciales, discrecionales',
  banks: 'Bancos',
  connections: {
    loading: 'Cargando…',
    loadError: 'No se pudieron cargar las conexiones.',
    none: 'Todavía no hay ningún banco conectado.',
    connectOne: 'Conecta uno',
    lastSync: (ago) => `Última sincronización: ${ago}`,
    active: 'Activa'
  },
  kpi: {
    income: 'Ingresos',
    spending: 'Gastos',
    netSavings: 'Ahorro neto',
    savingsRate: 'Tasa de ahorro',
    vsSameDays: 'frente a los mismos días del año anterior',
    vsSamePeriod: 'frente al mismo periodo del año anterior',
    points: (label) => `${label} (puntos)`,
    vsAverageMonths: (months) => `frente a la media de ${months} meses`,
    vsAverage: 'frente a la media',
    vsAveragePoints: 'frente a la media (puntos)',
    noHistory: 'Todavía no hay historial anterior con el que comparar',
    partlyCovered: 'El historial solo cubre una parte del año anterior',
    ofTypical: (typical) => `de un periodo habitual (${typical})`,
    progressLabel: (label) => `${label}: proporción de un periodo habitual`
  },
  monthly: {
    title: 'Últimos 12 meses',
    incomeAbove: (months, total, net) =>
      `Los ingresos superaron a los gastos en ${months} de ${total} meses; el neto de esos meses es ${net}.`,
    peak: (month, amount) => `El gasto alcanzó su máximo en ${month}, con ${amount}.`,
    partial: ' (parcial)',
    income: 'Ingresos',
    spending: 'Gastos',
    net: 'Neto',
    fadedBars: 'Las marcas atenuadas son meses parciales',
    netAbove: 'ingresos por encima de los gastos',
    netBelow: 'gastos por encima de los ingresos',
    netAboveZero: 'Neto positivo: los ingresos superaron a los gastos',
    netBelowZero: 'Neto negativo: los gastos superaron a los ingresos',
    incomeAndSpending: 'Ingresos y gastos',
    netPanel: 'Neto (ingresos menos gastos)',
    caption: (currency) => `Ingresos, gastos y neto por mes, en ${currency}`,
    month: 'Mes'
  }
};
