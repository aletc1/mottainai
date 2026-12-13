import type { Messages } from '../types';

export const market: Messages['market'] = {
  explorer: {
    title: 'Explora el mercado',
    leadEmpty: 'Acciones, ETFs, cripto, índices y materias primas.',
    lead: (total) => `${total} activos: acciones, ETFs, cripto, índices y materias primas.`,
    curatedNote: 'El orden es curado, no refleja la popularidad real.',
    searchLabel: 'Buscar por nombre, ticker o ISIN',
    view: 'Vista',
    viewCurated: 'Orden curado',
    viewByType: 'Por tipo',
    typeGroup: 'Tipo de activo',
    all: 'Todos',
    noResults: (query) =>
      `No hay resultados${query ? ` para «${query}»` : ''}. Prueba con otro nombre, un ticker o un ISIN.`,
    noResultsShort: 'No hay resultados.',
    seeAll: (total) => `Ver los ${total}`,
    seeMore: 'Ver más',
    loading: 'Cargando…'
  },
  classes: {
    stock: 'Acciones',
    etp: 'ETFs',
    crypto: 'Cripto',
    index: 'Índices',
    commodity: 'Materias primas',
    cash: 'Cuenta remunerada',
    other: 'Otros'
  },
  badge: {
    stock: 'Acción',
    etp: 'ETF',
    crypto: 'Cripto',
    index: 'Índice',
    commodity: 'Materia prima',
    cash: 'Cuenta remunerada',
    other: 'Otro'
  },
  sources: {
    seed: 'Catálogo propio'
  },
  disclaimer:
    'Información general, no asesoramiento financiero ni recomendación de compra o venta. Las rentabilidades pasadas no garantizan resultados futuros y los datos pueden tener retraso o errores.',
  page: {
    back: 'Volver al mercado',
    openBroker: 'Abrir en Trade Republic',
    currency: 'Divisa',
    basis: 'Base de la rentabilidad',
    basisTotal: 'Con dividendos',
    basisPrice: 'Solo precio',
    whatIs: (title) => `Qué es: ${title}`,
    noData: 'Sin datos',
    updated: 'act.'
  },
  notices: {
    inactive: 'Este activo ya no figura en el catálogo.',
    what: {
      quote: 'la cotización',
      history: 'el histórico',
      profile: 'los datos de la empresa',
      description: 'la descripción',
      dividends: 'los dividendos',
      other: 'algunos datos'
    },
    why: {
      rateLimited: 'la fuente nos limita las peticiones ahora mismo',
      timeout: 'la fuente tarda demasiado',
      other: 'la fuente no respondió'
    },
    couldNotUpdate: (what, why) => `No hemos podido actualizar ${what}: ${why}. Se muestra lo último guardado.`
  },
  chart: {
    title: 'Evolución del precio',
    info: 'El precio del activo en el periodo elegido. «1D» es el día de hoy minuto a minuto; el resto, cierres diarios. Con dividendos reinvertidos el precio se ajusta por los pagos.',
    range: 'Periodo',
    emptyToday: 'Sin datos de hoy: el mercado no ha operado todavía o la fuente no tiene datos intradía.',
    emptyDaily: 'Sin datos: no hay histórico de precios para este activo.',
    figureTitle: 'Precio',
    summary: (from, to, start, end, change) =>
      `Del ${from} al ${to} pasó de ${start} a ${end}${change ? ` (${change})` : ''}.`,
    tableCaption: (currency) => `Precio en ${currency}`,
    colTime: 'Hora',
    colDate: 'Fecha',
    colPrice: 'Precio',
    footer: (points, currency) => `${points} puntos · ${currency}`,
    converted: (from) => ` (convertido desde ${from} con los tipos diarios del BCE)`,
    fxUnavailable: ' · Sin tipos de cambio: se muestra en la divisa original',
    refreshes: ' · Se actualiza cada minuto'
  },
  quote: {
    title: 'Cotización',
    info: 'El último precio conocido y cómo se ha movido hoy. Con el mercado cerrado es el precio de cierre de la última sesión.',
    empty: 'Sin precio disponible: ninguna fuente ha dado una cotización para este activo.',
    open: 'Mercado abierto',
    closed: 'Mercado cerrado',
    dayRange: 'Rango del día',
    range52: 'Rango de 52 semanas',
    previousClose: 'Cierre anterior',
    volume: 'Volumen',
    exchange: 'Mercado',
    originalCurrency: 'Divisa original',
    convertedHint: 'Convertido con el último tipo del BCE'
  },
  risk: {
    title: 'Rentabilidad y riesgo',
    info: 'Qué ha rendido el activo en el pasado y cuánto ha oscilado por el camino. Se calcula con el histórico diario de precios; es el pasado, no una previsión.',
    empty: 'Sin datos: todavía no hay histórico suficiente para calcular la rentabilidad y el riesgo.',
    withDividends: 'Con dividendos reinvertidos',
    priceOnly: 'Solo precio, sin dividendos',
    summary: (basis, years, currency, date) =>
      `${basis}. Cifras de los últimos ${years} (hasta 10)${currency ? `, en ${currency}` : ''}. Calculado el ${date}.`,
    years: (value) => `${value} años`,
    annualised: 'Rentabilidad anualizada',
    annualisedHint: 'Todo el histórico, hasta 10 años',
    annualised5: 'Anualizada a 5 años',
    total: 'Rentabilidad total',
    volatility: 'Volatilidad anual',
    maxDrawdown: 'Caída máxima',
    bestYear: 'Mejor año',
    worstYear: 'Peor año',
    worst12: 'Peores 12 meses',
    ratio: 'Rentabilidad / riesgo',
    ratioHint: 'Anualizada entre volatilidad',
    positiveMonths: 'Meses positivos',
    lessHistory: (years) => `Sin datos: menos de ${years} años de histórico`
  },
  dividends: {
    title: 'Dividendos',
    info: 'Lo que el activo reparte a quien lo tiene. El dividendo anual lo da la fuente; la rentabilidad por dividendo es ese importe entre el precio actual. Un fondo de acumulación no reparte: reinvierte.',
    accumulating: 'Fondo de acumulación: no reparte dividendos, los reinvierte dentro del fondo.',
    empty: 'Sin datos: no consta ningún dividendo para este activo.',
    annual: 'Dividendo anual',
    annualHint: 'Según la fuente',
    yield: 'Rentabilidad por dividendo',
    ttm: 'Pagado en 12 meses',
    ttmHint: 'Suma de los pagos',
    payout: 'Payout',
    nextEx: 'Próxima fecha ex-dividendo',
    latest: 'Últimos dividendos',
    colExDate: 'Fecha ex-dividendo',
    colAmount: 'Importe'
  },
  keyData: {
    title: 'Datos clave',
    info: 'Qué es el activo y dónde cotiza: sector, país, mercado y su identificador (ISIN y ticker).',
    sector: 'Sector',
    industry: 'Industria',
    country: 'País',
    exchange: 'Mercado',
    currency: 'Divisa',
    ticker: 'Ticker',
    isin: 'ISIN',
    web: 'Web'
  },
  about: {
    title: 'Sobre el activo',
    info: 'Una descripción breve de qué es y a qué se dedica.',
    empty: 'Sin datos: no tenemos una descripción de este activo.',
    textFrom: 'Texto de',
    onWikipedia: (title) => `${title} en Wikipedia`,
    licence: (licence) => `, disponible bajo licencia ${licence}.`
  },
  catalogue: {
    title: 'Datos del catálogo',
    info: 'Cómo figura el activo en el catálogo del que partimos: su tipo tal cual lo da la fuente, el sector, el emisor y los índices a los que pertenece.',
    rawType: 'Tipo en el catálogo',
    sector: 'Sector',
    country: 'País',
    issuer: 'Emisor',
    indices: 'Índices'
  },
  simulator: {
    title: '¿Cuánto tendrías hoy?',
    info: 'Simula con datos reales del pasado: qué valdría hoy lo que habrías ahorrado cada mes, y qué valdría lo mismo invertido de golpe al principio. No es una previsión ni una promesa.',
    source: 'Calculado con el histórico de precios',
    indexNote:
      'Un índice no se puede comprar directamente: la simulación sirve de referencia de cómo se ha movido el mercado.',
    initial: (currency) => `Importe inicial (${currency})`,
    monthly: (currency) => `Aportación mensual (${currency})`,
    years: (n) => `Años: ${n}`,
    needAmount: 'Indica un importe inicial o una aportación mensual.',
    noHistory: 'Sin datos: este activo no tiene histórico suficiente para simular.',
    since: (month, truncated, months) =>
      `Desde ${month}${truncated ? ' (el histórico es más corto de lo pedido, así que empieza más tarde)' : ''}: ${months} aportaciones mensuales.`,
    contributed: 'Habrías aportado',
    todayMonthly: 'Hoy, aportando cada mes',
    todayLump: 'Hoy, todo de golpe al principio',
    figureTitle: 'Valor a lo largo del tiempo',
    figureSummary: (contributed, monthly, lump) =>
      `Con ${contributed} aportados, el ahorro mensual valdría hoy ${monthly} y la inversión de golpe ${lump}.`,
    legendContributed: 'Aportado',
    legendMonthly: 'Ahorro mensual',
    legendLump: 'Todo de golpe',
    tableCaption: (currency) => `Valor de la simulación en ${currency}`,
    colDate: 'Fecha'
  },
  admin: {
    title: 'Datos de mercado',
    description: 'Datos de referencia globales del explorador de activos. No son datos de una familia.',
    personalOff: 'Las fuentes de uso personal están desactivadas: no hay precios ni histórico.',
    sources: 'Fuentes',
    failures: (n, code) => `${n} fallos (${code})`,
    ok: 'ok',
    lastOk: (ago) => `último ok ${ago}`,
    refreshNow: 'Actualizar ahora',
    refreshCatalogue: 'Actualizar catálogo',
    refreshFx: 'Actualizar tipos de cambio',
    refreshCrypto: 'Actualizar cripto',
    warmup: 'Precalentar perfiles',
    venue: 'Mercado',
    refreshEod: 'Actualizar cierre del día',
    queued: 'En cola.',
    couldNotQueue: 'No se pudo poner en cola la ejecución.',
    recentRuns: 'Ejecuciones recientes',
    runs: 'Ejecuciones',
    noRuns: 'Todavía no hay ejecuciones.',
    needsDecision: (n) => `Pendiente de decisión (${n})`,
    issues: 'Incidencias',
    nothing: 'Nada que revisar.',
    classUnknown: 'Clase desconocida',
    noSymbol: 'Sin símbolo de Yahoo',
    catalogueType: (type) => `tipo en el catálogo: ${type}`,
    class: 'Clase',
    symbolFor: (name) => `Símbolo de Yahoo para ${name}`,
    symbolPlaceholder: 'Símbolo de Yahoo',
    set: 'Fijar',
    runLine: (trigger, date, ok, total, failed, skipped) =>
      `${trigger} · ${date}${total > 0 ? ` · ${ok}/${total} ok, ${failed} fallidas, ${skipped} omitidas` : ''}`
  }
};
