import type { Messages } from '../types';

/** «En el foco» (INV-8): las listas semanales, sus movimientos, el bloque del embudo de una acción y los filtros del explorador. Información general con reglas fijas, nunca un consejo. */
export const focus: Messages['market']['focus'] = {
  tabs: { label: 'Secciones del mercado', explore: 'Explorar', focus: 'En el foco' },
  title: 'En el foco',
  lead: 'Cada lunes un embudo con reglas fijas, iguales para todos, ordena las empresas que puede evaluar. Cada lista muestra las mejores de su ámbito.',
  coreSatellite:
    'Recordatorio: muchas guías limitan las acciones sueltas a un 5–10 % de la cartera, el «satélite», alrededor de un núcleo diversificado.',
  fixedNotes: [
    'Información general, no asesoramiento.',
    'Una lista calculada con reglas fijas e iguales para todos, no una recomendación.',
    'La rentabilidad pasada no garantiza la futura.'
  ],
  regions: {
    US: 'EE. UU.',
    Europe: 'Europa',
    Japan: 'Japón',
    AsiaPacific: 'Asia-Pacífico',
    Canada: 'Canadá',
    Other: 'Otros'
  },
  scope: {
    label: 'Ámbito de la lista',
    global: 'Global',
    region: 'Región',
    sector: 'Sector',
    industry: 'Industria',
    index: 'Índice',
    allRegions: 'Todas las regiones',
    allSectors: 'Todos los sectores',
    allIndustries: 'Todas las industrias',
    noIndex: 'Ningún índice',
    name: (parts) => parts.join(' · '),
    invalid: 'Esa lista no existe. Elige un ámbito con los selectores.',
    unranked: 'Esta región aún no entra en el embudo.',
    unrankedHint: (ranked) => `Por ahora el embudo solo ordena: ${ranked}.`,
    fewer: (n, size) => `${n} empresas cumplen las reglas en este ámbito (una lista admite hasta ${size}).`,
    empty: 'Esta semana ninguna empresa está ordenada en este ámbito.'
  },
  week: {
    label: 'Semana',
    runOf: (date) => `Embudo del ${date}`,
    previous: 'Semana anterior',
    next: 'Semana siguiente',
    pick: 'Elegir una semana',
    option: (date, version) => `${date} · parámetros v${version}`,
    version: (version) => `parámetros v${version}`,
    regionData: (region, accounts, prices) => `${region}: datos contables leídos ${accounts} · precios del ${prices}`,
    range: (oldest, newest) => (oldest === newest ? oldest : `${oldest}–${newest}`),
    explainLabel: '¿Qué es este embudo?',
    explain: [
      'Un código aplica cada semana las mismas reglas a las empresas de las que tiene cuentas y precios guardados, y las ordena con una puntuación de 0 a 100.',
      'La lista muestra las mejores del ámbito. Es la misma para todos y no sabe quién la lee ni qué tiene.',
      'Es información general: una clasificación con reglas fijas, no una recomendación.'
    ],
    howLink: 'Cómo se calcula'
  },
  how: {
    title: 'Cómo se calcula el embudo',
    intro:
      'Una vez por semana se aplican los mismos cinco pasos a cada empresa, en este orden. Una empresa se detiene en el primer paso que no supera, y la página dice cuál.',
    stages: (q) => [
      {
        name: 'Universo',
        text: `Acciones ordinarias de las regiones ordenadas, con un precio reciente (de como mucho ${q.priceDays} días), un valor de mercado de al menos ${q.cap}, al menos ${q.minYears} años de cuentas y un sector.`
      },
      {
        name: 'Exclusiones',
        text: `Se dejan fuera los bancos, las aseguradoras, otras financieras y las sociedades inmobiliarias de inversión, y las empresas cuyas últimas cuentas tienen más de ${q.months} meses.`
      },
      {
        name: 'Filtros',
        text: `Caja libre positiva en casi todos los últimos años, deuda neta de como mucho ${q.debt} veces el EBITDA y un número de acciones que crece como mucho un ${q.growth} al año durante ${q.shareYears} años.`
      },
      {
        name: 'Calidad',
        text: 'Cuánto resultado operativo saca la empresa de sus activos, comparado con el resto de empresas de su sector.'
      },
      {
        name: 'Precio',
        text: 'La caja libre frente al valor de mercado y el valor de empresa frente al EBITDA, comparados con su sector. La puntuación es la media de los percentiles de calidad y de precio, de 0 a 100.'
      }
    ],
    lists: (q) =>
      `Una lista reúne las ${q.focusSize} mejores de su ámbito; la global admite como mucho ${q.perSector} empresas de un mismo sector. El rango de valoración es un rango con reglas fijas, no una previsión: beneficio por acción dentro de ${q.valuationYears} años por un PER de salida, descontado al ${q.discount} anual.`
  },
  filters: {
    label: 'Filtros',
    noAlerts: 'Sin alertas ⛔',
    noDebtAlerts: 'Sin alertas de deuda',
    hidden: (n) => `${n} ocultas por el filtro`,
    hiddenHint: 'Los puestos no cambian: las empresas ocultas conservan su lugar.'
  },
  list: {
    caption: (scope, date) => `Empresas en el foco: ${scope}, embudo del ${date}`,
    rank: 'Puesto',
    move: 'Movimiento',
    company: 'Empresa',
    where: 'Región y sector',
    checks: 'Comprobaciones',
    score: 'Puntuación',
    range: 'Precio frente al rango de valoración',
    implied: 'Rentabilidad implícita',
    since: 'En el foco desde',
    price: 'Precio',
    globalRank: (n) => `Global n.º ${n}`,
    up: (n) => `↑ ${n}`,
    down: (n) => `↓ ${n}`,
    new: 'Nueva',
    same: '=',
    upWords: (n) => `Sube ${n} ${n === 1 ? 'puesto' : 'puestos'}`,
    downWords: (n) => `Baja ${n} ${n === 1 ? 'puesto' : 'puestos'}`,
    newWords: 'Nueva en la lista',
    sameWords: 'El mismo puesto que la semana pasada',
    sinceGlobal: 'en la lista global',
    sinceRegion: (region) => `en la lista de ${region}`,
    sinceLine: (date, weeks) => `${date} · ${weeks} ${weeks === 1 ? 'semana' : 'semanas'} seguidas`,
    noSince: 'No estaba antes en la lista',
    scoreInfo:
      'La puntuación va de 0 a 100: es la media de cómo se compara la empresa con su sector en calidad y en precio. Ordena las empresas con reglas fijas y no juzga a ninguna.',
    scoreFigures: (quality, price) => `calidad ${quality} · precio ${price}`,
    scoreLabel: 'Cómo se hace la puntuación',
    priceOn: (price, date) => `${price} · ${date}`,
    priceUnknownDate: (price) => `${price}`,
    checksCounts: (alerts, warnings, ok) =>
      `${alerts} ${alerts === 1 ? 'alerta' : 'alertas'}, ${warnings} ${warnings === 1 ? 'aviso' : 'avisos'}, ${ok} bien`,
    noChecks: 'Aún sin comprobaciones',
    open: (name) => `Abrir ${name}`,
    noRange: 'Sin rango',
    noReturn: '—'
  },
  bar: {
    label: (price, low, base, high, position) =>
      `Precio de hoy ${price}; rango de valoración de ${low} a ${high}, base ${base}. ${position}`,
    noPrice: (low, base, high) => `Rango de valoración de ${low} a ${high}, base ${base}.`,
    below: 'El precio está por debajo del valor más bajo del rango.',
    within: 'El precio está dentro del rango.',
    above: 'El precio está por encima del valor más alto del rango.',
    reasons: {
      'no-eps': 'Faltan los beneficios por acción, así que no hay rango.',
      'negative-eps': 'Los beneficios por acción son negativos, así que no hay rango.',
      'few-eps-years': (q) => `Hay menos de ${q.minEpsYears} años de beneficios, así que no hay rango.`,
      'growth-unmeasurable':
        'Su crecimiento de beneficios no se puede medir con los años disponibles, así que no hay rango.',
      'no-price': 'No hay un precio reciente, así que no hay rango.',
      'no-exit-pe': 'No hay un PER con el que valorarla, así que no hay rango.',
      'stopped-before-valuation': 'El embudo se detuvo antes de poder calcular un rango.'
    }
  },
  movements: {
    title: 'Movimientos de la semana',
    previous: (date) => `Comparado con el embudo del ${date}.`,
    first: 'Es el primer embudo, así que todas las empresas de la lista son nuevas.',
    none: 'Ninguna empresa entró, salió ni se movió en este ámbito.',
    entered: 'Entraron',
    exited: 'Salieron',
    biggest: 'Mayores cambios',
    enteredLine: (rank) => `entra en el puesto ${rank}`,
    movedLine: (from, to) => `pasa del puesto ${from} al puesto ${to}`,
    exitedLine: (previous, now, why) =>
      `${previous === null ? 'sale' : `sale (antes ${previous}${now === null ? '' : `, ahora ${now}`})`}: ${why}`,
    stage: (stage) => `se detuvo en el paso «${stage}»`,
    paramsNote:
      'Los parámetros del embudo cambiaron desde el embudo anterior, así que todos los movimientos de esta semana lo indican.',
    storedNote: 'Guardados con el embudo.',
    computedNote: 'Calculados a partir de los dos embudos.'
  },
  stages: ['Universo', 'Exclusiones', 'Filtros', 'Calidad', 'Precio', 'Puntuada'],
  reasons: {
    score: 'bajó su puntuación',
    scoreMoved: 'cambió su puntuación o la de las demás',
    sectorCap: (q) => `el límite de ${q.perSector} por sector la dejó fuera`,
    leftScope: 'ya no está en este ámbito',
    notEvaluated: 'el embudo no la evaluó esta semana',
    params: 'cambiaron los parámetros del embudo',
    paramsAnd: (inner) => `cambiaron los parámetros del embudo (${inner})`,
    failsFilter: (condition) => `ya no cumple: ${condition}`,
    failsFilterNow: (condition) => `no cumple: ${condition}`,
    missingData: (what) => `faltan datos de ${what}`,
    unknown: 'el embudo la valoró de otra forma',
    conditions: {
      inactive: 'el activo no está activo',
      'security-type': 'no es una acción ordinaria (es un certificado, un fondo o una acción preferente)',
      'shell-company': 'es una sociedad vacía',
      region: 'su región no se ordena',
      'share-class': 'es otra clase de acciones de una empresa ya contada',
      'min-market-cap': (q) => `su valor de mercado es inferior a ${q.cap}`,
      'excluded-financial': 'es un banco, una aseguradora u otra financiera, que el embudo deja fuera',
      'excluded-reit': 'es una sociedad inmobiliaria de inversión, que el embudo deja fuera',
      'stale-accounts': (q) => `sus últimas cuentas tienen más de ${q.months} meses`,
      'fcf-positive': 'su caja libre no fue positiva con la frecuencia necesaria en los últimos años',
      'net-debt-ebitda': (q) => `su deuda neta es superior a ${q.debt} veces su EBITDA`,
      dilution: (q) => `su número de acciones crece más de un ${q.growth} al año`
    },
    missing: {
      'no-symbol': 'un símbolo de precio',
      'no-market-cap': 'su valor de mercado',
      'no-price': 'un precio reciente',
      'stale-price': (q) => `un precio de los últimos ${q.priceDays} días`,
      'few-years': (q) => `${q.minYears} años de cuentas`,
      'no-sector': 'su sector',
      'free-cash-flow': 'caja libre',
      'net-debt': 'deuda neta',
      ebitda: 'EBITDA',
      shares: 'su número de acciones',
      'operating-income': 'resultado operativo',
      'total-assets': 'activos totales',
      fx: 'un tipo de cambio para sus cuentas'
    }
  },
  states: {
    loading: 'Cargando la lista…',
    firstRun: 'El primer embudo se calcula el lunes a las 06:00.',
    failed: 'El último cálculo del embudo falló. No se muestra nada hasta que el siguiente salga bien.',
    failedWithPrevious: 'El último cálculo del embudo falló; se muestra el anterior.',
    runNotFound: 'Esa semana no existe. Elige una de la lista.',
    offline: (loaded) => `Sin conexión. Esta es la última lista que cargaste, el ${loaded}.`,
    offlineNone: 'Sin conexión y todavía no hay ninguna lista guardada en este dispositivo.',
    loadedOn: (date) => `cargada el ${date}`
  },
  block: {
    title: 'Embudo y fundamentales',
    info: 'Dónde está esta acción en el embudo semanal: su puesto entre las empresas que ordena, por qué, y un rango de valoración calculado con reglas fijas. Es información general, no una recomendación.',
    loading: 'Cargando el embudo…',
    failed: 'No se pudo cargar el embudo.',
    source: (date, version) => `embudo semanal del ${date} · parámetros v${version}`,
    unranked: 'Esta región aún no entra en el embudo.',
    unrankedHint:
      'El embudo no ordena la región de esta acción, así que no tiene puesto ni rango de valoración. Sus cuentas están en el bloque de cuentas anuales.',
    notEvaluated: 'El último embudo no evaluó esta acción.',
    standing: 'Dónde está esta semana',
    rankOf: (rank, total) => `Puesto ${rank} de ${total} en el ranking global`,
    rankNoTotal: (rank) => `Puesto ${rank} en el ranking global`,
    inFocusGlobal: (since, weeks) => `en el foco global desde el ${since} (${weeks})`,
    inFocusRegion: (region, since, weeks) => `en el foco de ${region} desde el ${since} (${weeks})`,
    weeks: (n) => `${n} ${n === 1 ? 'semana' : 'semanas'} seguidas`,
    notInFocus: 'Esta semana no está en las listas del foco.',
    notRanked: (why) => `No entra en el ranking: ${why}`,
    dataSource: (source) => `Se buscó en ${source}, que no tiene la cifra.`,
    stoppedAt: (stage) => `Se detuvo en el paso «${stage}».`,
    timesEntered: (n) => `Ha entrado ${n} ${n === 1 ? 'vez' : 'veces'} en la lista global.`,
    why: 'Por qué',
    peersSector: 'su sector',
    peersAll: 'todas las empresas',
    peersAllNote: 'Su sector tenía muy pocas empresas, así que se compara con todas.',
    quality: (pct, peers) => `Saca más de sus activos que el ${pct} % de ${peers}.`,
    fcfYield: (pct, peers) => `Caja libre sobre valor de mercado por encima de la del ${pct} % de ${peers}.`,
    evEbitda: (pct, peers) => `Más barata frente a su EBITDA que el ${pct} % de ${peers}.`,
    ratios: 'Las cifras detrás',
    ratiosCaption: 'Ratios que usa el embudo, con su año fiscal, moneda y fuente',
    ratio: 'Cifra',
    value: 'Valor',
    detail: 'Año fiscal y fuente',
    ratioNames: {
      quality: 'Resultado operativo sobre activos totales',
      fcfYield: 'Caja libre sobre valor de mercado',
      evEbitda: 'Valor de empresa sobre EBITDA',
      netDebtEbitda: 'Deuda neta sobre EBITDA',
      shareGrowth: 'Crecimiento anual del número de acciones',
      pe: 'Precio sobre beneficio'
    },
    figureLine: (year, currency, source) => [year, currency, source].filter(Boolean).join(' · '),
    bases: {
      reported: 'tal como se informó',
      'operating-cash-flow-minus-capex': 'derivada: flujo de caja operativo menos inversiones',
      'operating-income-plus-depreciation': 'derivada: resultado operativo más amortizaciones',
      'total-debt-minus-cash': 'derivada: deuda total menos caja',
      diluted: 'número de acciones diluido',
      outstanding: 'acciones en circulación (no el número diluido)',
      'net-income-per-share-diluted': 'inferida: beneficio neto sobre acciones diluidas',
      'net-income-per-share-outstanding': 'inferida: beneficio neto sobre acciones en circulación (no la cifra diluida)'
    },
    range: 'Rango de valoración',
    rangeNote: 'Un rango calculado con reglas fijas, no un precio objetivo.',
    rangeInfo: (q) =>
      `El beneficio por acción se hace crecer ${q.valuationYears} años al ritmo propio de la empresa (entre límites fijos), se multiplica por un PER de salida y se descuenta al ${q.discount} anual. Los valores bajo, base y alto usan un crecimiento menor, igual y mayor y los cuartiles del PER. La rentabilidad implícita es la tasa anual que lleva el precio de hoy al valor base dentro de ${q.valuationYears} años, más la rentabilidad por dividendo si se conoce.`,
    rangeInfoLabel: 'Cómo se calcula el rango',
    low: 'Bajo',
    base: 'Base',
    high: 'Alto',
    implied: (value) => `Rentabilidad implícita: ${value} al año`,
    peSource: { own: 'PER de salida de su propio histórico', sector: 'PER de salida de su sector' },
    currencyNote: (accounts) => `Cifras en ${accounts}, la moneda de sus cuentas.`,
    noRange: 'Sin rango',
    path: 'Su recorrido',
    pathNote: 'Su puesto global en los últimos embudos. Un hueco es una semana en la que no estuvo ordenada.',
    pathSummary: (n, best, worst) =>
      `Ordenada en ${n} de los últimos embudos, entre el puesto ${best} y el puesto ${worst}.`,
    pathNone: 'No ha estado ordenada en los últimos embudos.',
    pathTitle: 'Puesto global en los últimos embudos',
    pathTable: 'Puesto en cada embudo',
    pathDate: 'Embudo',
    pathRank: 'Puesto',
    pathNoRank: 'Sin puesto',
    seeList: 'Ver la lista'
  },
  explorer: {
    filters: 'Filtros',
    openFilters: (n) => (n > 0 ? `Filtros (${n})` : 'Filtros'),
    sheetTitle: 'Filtrar el explorador',
    done: 'Hecho',
    clear: 'Quitar los filtros',
    region: 'Región',
    sector: 'Sector',
    industry: 'Industria',
    allRegions: 'Todas las regiones',
    allSectors: 'Todos los sectores',
    allIndustries: 'Todas las industrias',
    inFocus: 'En el foco esta semana',
    screen: 'Cumple el filtro inicial',
    noAlerts: 'Sin alertas ⛔',
    noDebtAlerts: 'Sin alertas de deuda',
    stocksOnly:
      'Región, sector, industria, «en el foco» y el filtro inicial solo existen para las acciones: los demás tipos quedan a cero.',
    screenBadge: (s) => `Filtro inicial · ${s.met}/${s.met + s.notMet + s.noData + s.notApplicable}`,
    screenBadgeLabel: (s) =>
      `Filtro inicial: ${s.met} cumplidos, ${s.notMet} no cumplidos, ${s.noData} sin datos${s.notApplicable > 0 ? `, ${s.notApplicable} no aplican` : ''}`,
    focusBadge: (rank) => `En el foco · n.º ${rank}`,
    focusBadgeLabel: (rank) => `En el foco esta semana, puesto ${rank}`
  }
};
