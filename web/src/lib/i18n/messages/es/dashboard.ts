import type { Messages } from '../types';

export const dashboard: Messages['dashboard'] = {
  showChart: 'Mostrar gráfico',
  showTable: 'Mostrar tabla',
  change: {
    noData: (label) => `Sin datos ${label}`,
    up: 'Sube',
    down: 'Baja',
    unchanged: 'Sin cambios'
  },
  nature: {
    fixed: 'Fijos',
    essential: 'Esenciales',
    discretionary: 'Discrecionales',
    variable: 'Variables (según ingresos)',
    unassigned: 'Sin naturaleza definida',
    explore: (label: string) => `Explorar ${label}`,
    movements: 'Movimientos',
    movementsOf: (label: string) => `Ver los movimientos de ${label}`,
    total: 'de gasto',
    noSpending: 'Sin gastos en este periodo.'
  },
  holder: {
    whose: 'De quién es el dinero',
    everyone: 'Todos',
    me: 'Yo',
    member: 'Miembro',
    joint: 'Cuentas conjuntas'
  },
  period: {
    group: 'Periodo',
    type: 'Tipo de periodo',
    kinds: { month: 'Mes', quarter: 'Trimestre', year: 'Año', custom: 'Personalizado' },
    from: 'Desde',
    to: 'Hasta',
    previous: 'Periodo anterior',
    next: 'Periodo siguiente',
    quarterLabel: (quarter, year) => `T${quarter} ${year}`
  },
  search: {
    label: 'Buscar una categoría o etiqueta',
    placeholder: 'Buscar una categoría o etiqueta…',
    matches: 'Coincidencias',
    nothing: 'No hay coincidencias.',
    category: 'Categoría',
    tag: 'Etiqueta'
  }
};
