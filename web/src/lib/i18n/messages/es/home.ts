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
    title: 'Categorías de gasto principales',
    incomeTitle: 'Fuentes de ingresos principales',
    noSpending: 'Sin gastos en este periodo.',
    noIncome: 'Sin ingresos en este periodo.',
    shareOfIncome: (share) => `${share} de los ingresos`,
    uncategorised: 'Sin categoría',
    total: 'en total',
    other: 'Otras categorías',
    shareOfSpending: (share) => `${share} del gasto`,
    vsUsual: (amount) => `frente a lo habitual (${amount})`,
    vsUsualToDate: (amount) => `frente a lo habitual hasta hoy (${amount})`
  },
  cards: {
    title: 'Tus tarjetas',
    add: 'Añadir una tarjeta',
    edit: 'Editar',
    editCard: (title: string) => `Editar la tarjeta ${title}`,
    moveUp: (title: string) => `Subir ${title}`,
    moveDown: (title: string) => `Bajar ${title}`,
    empty:
      'Sigue lo que te importa: una casa, tus préstamos, una suscripción. Una tarjeta suma los movimientos de una categoría y/o una etiqueta, y Claude puede crearla por ti.',
    noMovements: 'Sin movimientos en este periodo',
    total: 'Total',
    caption: (title: string) => `${title}: lo que suma cada fila`,
    concept: 'Fila',
    period: 'Este periodo',
    allTime: 'Desde siempre',
    overlap: (n: number) =>
      `${n} ${n === 1 ? 'movimiento se cuenta' : 'movimientos se cuentan'} en más de una fila, así que las filas suman más que los movimientos.`,
    sign: { net: 'neto', debit: 'dinero que sale', credit: 'dinero que entra' } as Record<string, string>,
    editor: {
      newTitle: 'Nueva tarjeta',
      editTitle: 'Editar tarjeta',
      title: 'Título',
      hint: 'Cada fila suma los movimientos contabilizados de una categoría y/o una etiqueta, con sus subcategorías. Con las dos, un movimiento debe cumplir ambas.',
      showAllTime: 'Mostrar la columna «desde siempre»',
      showAllTimeHint: 'Junto al periodo, muestra lo que suma cada fila en todo el historial.',
      rows: 'Filas',
      label: 'Nombre',
      category: 'Categoría',
      tag: 'Etiqueta',
      anyCategory: 'Cualquier categoría',
      anyTag: 'Cualquier etiqueta',
      counts: 'Cuenta',
      net: 'Neto (entra menos sale)',
      debit: 'Solo dinero que sale',
      credit: 'Solo dinero que entra',
      addRow: 'Añadir una fila',
      removeRow: (n: number) => `Quitar la fila ${n}`,
      rowUp: (n: number) => `Subir la fila ${n}`,
      rowDown: (n: number) => `Bajar la fila ${n}`,
      needNode: 'Cada fila necesita un nombre y una categoría o una etiqueta.',
      save: 'Guardar',
      saving: 'Guardando…',
      cancel: 'Cancelar',
      delete: 'Borrar esta tarjeta',
      confirmDelete: 'Sí, borrarla',
      deleteNote: 'Solo se borra la tarjeta; tus movimientos no se tocan.'
    }
  },
  biggest: {
    title: 'Movimientos mayores',
    subtitle:
      'Los movimientos contabilizados más grandes del periodo, de entrada o de salida. No se incluyen las transferencias entre tus cuentas.',
    none: 'Sin movimientos en este periodo.',
    uncategorised: 'Sin categoría',
    kinds: {
      Expense: 'Gasto',
      Income: 'Ingreso',
      Transfer: 'Transferencia',
      Saving: 'Ahorro',
      Refund: 'Reembolso',
      Uncategorised: 'Sin categoría'
    } as Record<string, string>,
    noText: 'Sin descripción',
    share: 'Los importes son tu parte de cada movimiento.'
  },
  moneyFlow: {
    title: '¿Adónde fue el dinero?',
    income: 'Ingresos',
    spending: 'Gastos',
    net: 'Ingresos menos gastos',
    netHint: 'antes de ahorro, inversiones y préstamos',
    ownAccounts: 'Entre tus propias cuentas',
    change: 'Variación del efectivo',
    summary: (net: string, change: string) =>
      `Los ingresos menos los gastos fueron ${net}; tras el ahorro, las inversiones, los préstamos y otras transferencias, el efectivo varió en ${change}.`,
    moneyIn: 'Dinero que entra',
    moneyOut: 'Dinero que sale',
    subtotal: 'Subtotal o total',
    totalBelowZero: 'Total por debajo de cero',
    readNote:
      'Cada barra parte de cero y muestra ese paso por sí solo: verde es dinero que entra y rojo dinero que sale. La columna «Queda» guarda el saldo acumulado, paso a paso.',
    balanceAfter: (balance) => `Queda: ${balance}`,
    balance: 'Queda',
    caption: (currency: string) => `Adónde fue el dinero, en ${currency}`,
    step: 'Paso',
    amount: 'Importe',
    movements: 'Movimientos',
    ownAccountsNote:
      'El dinero movido entre tus propias cuentas debería quedar en casi nada. Lo que sobra fue a una cuenta que no está conectada, o vino de ella.'
  },
  natureTitle: 'Fijos, esenciales, discrecionales y variables',
  banks: 'Bancos',
  connections: {
    allAccounts: 'Todas las cuentas',
    loading: 'Cargando…',
    loadError: 'No se pudieron cargar las conexiones.',
    none: 'Todavía no hay ningún banco conectado.',
    connectOne: 'Conecta uno',
    lastSync: (ago) => `Última sincronización: ${ago}`,
    caption: 'Bancos y cuentas, con el saldo que informa cada una',
    account: 'Cuenta',
    balance: 'Saldo',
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
    vsUsual: (amount) => (amount ? `frente a lo habitual (${amount})` : 'frente a lo habitual'),
    vsUsualToDate: (amount) => `frente a lo habitual hasta hoy (${amount})`,
    vsAveragePoints: 'frente a la media (puntos)',
    noHistory: 'Todavía no hay historial anterior con el que comparar',
    partlyCovered: 'El historial solo cubre una parte del año anterior',
    partlyCoveredFrom: (start: string) =>
      `El año anterior solo está cubierto en parte: el historial empieza el ${start}`,
    noMovementsYet: 'sin movimientos todavía'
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
