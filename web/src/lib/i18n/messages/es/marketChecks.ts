import type { Messages } from '../types';
import type { CheckFacts } from '@/pages/market/checks/check-facts';

/** «6 bien · 2 sin datos · 1 no aplica»: las cuentas por separado, nunca sumadas. */
function collapsedCounts(ok: number, noData: number, notApplicable: number) {
  return [
    ...(ok > 0 ? [`${ok} bien`] : []),
    ...(noData > 0 ? [`${noData} sin datos`] : []),
    ...(notApplicable > 0 ? [`${notApplicable} ${notApplicable === 1 ? 'no aplica' : 'no aplican'}`] : [])
  ].join(' · ');
}

/** Las comprobaciones de una acción (INV-7): información general calculada con reglas fijas, nunca un veredicto. */
export const checks: Messages['market']['checks'] = {
  title: 'Comprobaciones',
  info: 'Comprobaciones breves, en lenguaje llano, que un código calcula igual para todas las acciones a partir de datos guardados: si está cara, si es un buen negocio, si puede con su deuda, si es arriesgada y si los datos son fiables. Solo cuentan cuántas están bien, en aviso o en alerta: no hay una nota global y son información general sobre la acción.',
  summary: (alerts, warnings, ok, noData) =>
    [
      `${alerts} ${alerts === 1 ? 'alerta' : 'alertas'}`,
      `${warnings} ${warnings === 1 ? 'aviso' : 'avisos'}`,
      `${ok} bien`,
      ...(noData > 0 ? [`${noData} sin datos`] : [])
    ].join(' · '),
  computed: (date) => `calculado el ${date}`,
  version: (version) => `umbrales v${version}`,
  weeklyRun: (date) => `embudo semanal del ${date}`,
  loading: 'Cargando las comprobaciones…',
  failed: 'No se pudieron cargar las comprobaciones.',
  empty: 'Todavía no hay comprobaciones para esta acción.',
  none: 'Sin comprobaciones calculadas.',
  whyShow: '¿Por qué importa?',
  showCollapsed: (ok, noData, notApplicable) => `Mostrar ${collapsedCounts(ok, noData, notApplicable)}`,
  hideCollapsed: 'Ocultarlas',
  collapsedInQuestion: (ok, noData, notApplicable) => `Ocultas: ${collapsedCounts(ok, noData, notApplicable)}`,
  seeFigure: 'Ver de dónde sale la cifra',
  fixedNotes: ['Información general, no asesoramiento.', 'La rentabilidad pasada no garantiza la futura.'],
  admin: {
    title: 'Comprobaciones',
    description:
      'Umbrales fijos de las comprobaciones en lenguaje llano de cada acción. Cambiar cualquier valor sube la versión; las comprobaciones se recalculan cada noche y tras cada ejecución semanal del embudo.',
    refresh: 'Ejecutar las comprobaciones',
    version: (version, hash) => `Versión de umbrales ${version ?? '—'} (${hash})`,
    unpublished: 'Estos umbrales todavía no los ha publicado ninguna ejecución.',
    thresholds: 'Umbrales',
    thresholdsCaption: 'Todos los umbrales de las comprobaciones y su valor actual',
    name: 'Nombre',
    value: 'Valor',
    reference: {
      title: 'Referencia sin riesgo',
      description:
        'La rentabilidad de un activo sin riesgo (por ejemplo la letra del Tesoro a 12 meses) con la que se compara la rentabilidad implícita. Sin ella, la rentabilidad solo se compara con el 9 %.',
      current: (rate, label, date) => `Ahora: ${rate} (${label}, ${date}).`,
      none: 'Sin definir.',
      rate: 'Rentabilidad (% anual)',
      label: 'Fuente o nombre',
      asOf: 'A fecha de',
      save: 'Definir referencia',
      saved: 'Guardado.',
      previous: 'Valores anteriores'
    },
    runs: {
      title: 'Últimas ejecuciones',
      caption: 'Las últimas ejecuciones de las comprobaciones',
      none: 'Todavía no hay ejecuciones.',
      asOf: 'A fecha de',
      version: 'Versión',
      evaluated: 'Acciones',
      changed: 'Cambiadas',
      duration: 'Segundos'
    },
    counts: {
      title: 'Acciones por comprobación y nivel',
      caption: 'Número de acciones en cada nivel, por comprobación',
      region: 'Región',
      allRegions: 'Todas las regiones',
      check: 'Comprobación',
      none: 'Todavía no se ha calculado nada.'
    },
    noData: {
      title: 'Dónde faltan más datos',
      caption: 'Motivos de «Sin datos», por comprobación',
      reason: 'Motivo',
      count: 'Acciones',
      none: 'Ninguna acción carece de datos.',
      stock: 'Acción',
      stocksTitle: 'Acciones con más comprobaciones sin datos',
      checks: 'Comprobaciones'
    }
  },
  questions: {
    expensive: '¿Está cara?',
    business: '¿Es un buen negocio?',
    debt: '¿Puede con su deuda?',
    risk: '¿Es arriesgada?',
    data: '¿Son fiables los datos?'
  },
  levels: {
    Ok: 'Bien',
    Warn: 'Aviso',
    Alert: 'Alerta',
    Info: 'Información',
    NoData: 'Sin datos',
    NotApplicable: 'No aplica'
  },
  notApplicable: (reason) =>
    reason === 'financial'
      ? 'No aplica a bancos ni aseguradoras: su flujo de caja, sus márgenes y su deuda no son comparables con los de otras empresas.'
      : 'No aplica a esta empresa.',
  reference: {
    set: (rate, label, date) => `Referencia sin riesgo: ${rate} (${label}, ${date}).`,
    notSet: 'La referencia sin riesgo no está definida, así que la rentabilidad solo se compara con el 9 %.'
  },
  reason: (reason, rule) => {
    const direct: Record<string, string> = {
      'no-funnel-region': 'Sin datos: esta región aún no entra en el embudo.',
      'not-evaluated': 'Sin datos: el embudo semanal no ha evaluado esta acción.',
      'no-price': 'Sin datos: no hay precio con el que comparar.',
      'no-accounts': 'Sin datos: no hay cuentas anuales guardadas.',
      'no-eps': 'Sin datos: no hay beneficio por acción.',
      'negative-eps': 'Sin datos: el beneficio por acción es negativo, así que no hay PER.',
      'no-history': 'Sin datos: el histórico de precios aún no se ha cargado.',
      'few-pe-points': 'Sin datos: menos de tres años con beneficio y precio guardado.',
      'few-years': 'Sin datos: pocos años de cuentas.',
      'no-revenue': 'Sin datos: esta fuente no da los ingresos.',
      'no-quality': 'Sin datos: el embudo semanal no tiene su rentabilidad.',
      'no-net-debt': 'Sin datos: no hay deuda neta.',
      'no-ebitda': 'Sin datos: no hay EBITDA.',
      'no-shares': 'Sin datos: no hay un número de acciones comparable en los dos años.',
      'no-dividend-data': 'Sin datos: no hay dividendos pagados.',
      'no-fcf': 'Sin datos: no hay flujo de caja libre.',
      'few-region-peers': 'Sin datos: hay pocas acciones de su región con histórico guardado con las que comparar.'
    };
    const valuation: Record<string, string> = {
      'no-eps': 'no hay beneficio por acción',
      'negative-eps': 'el beneficio por acción es negativo',
      'few-eps-years': 'pocos años de beneficios',
      'growth-unmeasurable': 'no se puede medir el crecimiento del beneficio',
      'no-price': 'no hay precio',
      'no-exit-pe': 'no hay PER de referencia',
      fx: 'no hay tipo de cambio'
    };
    const [head, rest] = (reason ?? '').split(/:(.*)/s);
    if (head === 'not-in-funnel') return `Sin datos: el embudo semanal la dejó fuera (${rule(rest)}).`;
    if (head === 'no-valuation') return `Sin datos: no hay rango de valoración (${valuation[rest] ?? rest}).`;
    return direct[head] ?? 'Sin datos.';
  },
  origin: {
    title: 'De dónde salen los datos',
    note: (note, names) => {
      const figures: Record<string, string> = {
        ebitda: 'el EBITDA',
        freeCashFlow: 'el flujo de caja libre',
        netDebt: 'la deuda neta',
        dividendsPaid: 'los dividendos pagados',
        operatingIncome: 'el resultado operativo',
        revenue: 'los ingresos',
        epsDiluted: 'el beneficio por acción',
        dilutedShares: 'el número de acciones'
      };
      const flags: Record<string, string> = {
        derived: 'se construyó a partir de otras cifras',
        inferred: 'se dedujo (una cifra ausente se contó como cero)',
        'depreciation-only': 'usa solo la depreciación',
        fallback: 'viene de un concepto alternativo del informe',
        'ifrs18-break': 'cambia de definición con la NIIF 18'
      };
      if (note === 'personal-use-source')
        return 'Las cuentas vienen de una fuente de uso personal (Yahoo Finance), no de un informe oficial.';
      if (note === 'sector:draft-map')
        return 'El sector sale de las etiquetas de Yahoo con un mapa provisional, así que sus comparables pueden no ser los correctos.';
      if (note === 'sector:manual') return 'El sector se corrigió a mano.';
      if (note === 'sector:wikidata') return 'El sector viene de Wikidata, la fuente menos fiable.';
      if (note.startsWith('not-enough-data:'))
        return `Faltan datos para «${names(note.slice('not-enough-data:'.length))}».`;
      if (note.startsWith('figure:')) {
        const [, figure, flag] = note.split(':');
        return `${(figures[figure] ?? figure).replace(/^./, (c) => c.toUpperCase())} ${flags[flag] ?? flag}.`;
      }
      return note;
    }
  },
  order: {
    title: 'Antes de dar la orden',
    closed: (f: CheckFacts) =>
      `El mercado ${f.s.market} está cerrado ahora: una orden dada ahora espera a la apertura (${f.moment(f.s.opens, f.s.zone)}). Una orden limitada fija el precio que aceptas.`,
    break: (f: CheckFacts) =>
      `El mercado ${f.s.market} está en su pausa de mediodía hasta las ${f.moment(f.s.reopens, f.s.zone)}: una orden dada ahora espera a que reabra.`,
    edge: (f: CheckFacts) =>
      f.s.edge === 'opening'
        ? `Estás en los primeros ${f.n.minutes} minutos de la sesión: los precios suelen ser menos estables.`
        : `Estás en los últimos ${f.n.minutes} minutos de la sesión: los precios suelen ser menos estables.`,
    unavailable: (f: CheckFacts) => `Horario no disponible${f.s.market ? ` para ${f.s.market}` : ''}.`,
    coreSatellite: (f: CheckFacts) =>
      `Recordatorio: muchas guías limitan las acciones individuales al ${f.num(f.n.min, 0)}–${f.num(f.n.max, 0)} % de una cartera, el «satélite», alrededor de un núcleo diversificado.`
  },
  lines: {
    'price-vs-range': {
      name: 'Precio frente al rango de valoración',
      sentence: (f: CheckFacts) => {
        if (f.level === 'NoData') return '';
        const currency = f.s.currency;
        if (f.level === 'Ok')
          return `El precio (${f.money(f.n.price, currency)}) está por debajo del valor base del rango de valoración (${f.money(f.n.base, currency)}).`;
        if (f.level === 'Warn')
          return `El precio (${f.money(f.n.price, currency)}) está por encima del valor base (${f.money(f.n.base, currency)}) pero dentro del escenario optimista (${f.money(f.n.optimistic, currency)}).`;
        return `El precio (${f.money(f.n.price, currency)}) está por encima incluso del escenario optimista (${f.money(f.n.optimistic, currency)}).`;
      },
      why: 'El rango de valoración sale de reglas fijas (beneficio por acción dentro de cinco años por un PER, descontado al 9 % anual) y no es una previsión. Un precio por encima del valor base significa que el mercado ya paga más que el caso central de las reglas.'
    },
    'implied-return': {
      name: 'Rentabilidad implícita al precio de hoy',
      sentence: (f: CheckFacts) => {
        const value = f.pct(f.n.value);
        if (f.level === 'Ok')
          return `A este precio la rentabilidad implícita es del ${value} anual, al menos el ${f.pct(f.n.good, 0)}.`;
        if (f.n.reference === undefined)
          return `A este precio la rentabilidad implícita es del ${value} anual, por debajo del ${f.pct(f.n.good, 0)}.`;
        const reference = `${f.pct(f.n.reference)}, ${f.s.referenceLabel}, ${f.date(f.s.referenceDate)}`;
        return f.level === 'Warn'
          ? `A este precio la rentabilidad implícita es del ${value} anual: por debajo del ${f.pct(f.n.good, 0)} pero por encima de la referencia sin riesgo (${reference}).`
          : `A este precio la rentabilidad implícita es del ${value} anual, menos que la referencia sin riesgo (${reference}).`;
      },
      why: 'La rentabilidad implícita es la tasa anual que llevaría el precio de hoy al valor del escenario base dentro de cinco años, más la rentabilidad por dividendo. Compararla con una referencia sin riesgo, como las letras del Tesoro, muestra lo que tiene que compensar el riesgo extra de tener una acción.'
    },
    'pe-vs-history': {
      name: 'PER frente a su propia media',
      sentence: (f: CheckFacts) => {
        const where = `${f.num(f.n.current)} frente a una media de ${f.num(f.n.average)} en ${f.n.points} años (${f.s.firstYear}–${f.s.lastYear})`;
        if (f.level === 'Ok') return `El PER está en su media o por debajo: ${where}.`;
        if (f.level === 'Warn')
          return `El PER está por encima de su propia media, como mucho un ${f.pct(f.n.aboveWarn, 0)}: ${where}.`;
        return `El PER está más de un ${f.pct(f.n.aboveWarn, 0)} por encima de su propia media: ${where}.`;
      },
      why: 'El PER (precio entre beneficio por acción) es el precio dividido por el beneficio por acción de un año. Una empresa suele cotizar cerca de su media histórica, así que un PER muy por encima indica que el precio ha ido por delante de los beneficios.'
    },
    'fcf-years': {
      name: 'Años con flujo de caja libre positivo',
      sentence: (f: CheckFacts) =>
        f.level === 'Alert'
          ? `Generó flujo de caja libre en solo ${f.n.positive} de los últimos ${f.n.known} años.`
          : `Generó flujo de caja libre en ${f.n.positive} de los últimos ${f.n.known} años.`,
      why: 'El flujo de caja libre es el dinero que queda tras gestionar el negocio e invertir en él. Una empresa que lo genera casi todos los años puede pagar sus deudas y sus dividendos sin endeudarse más.'
    },
    'margin-trend': {
      name: 'Tendencia del margen operativo',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `El margen operativo es estable o sube (${f.pct(f.n.latest)} en ${f.s.lastYear}).`
          : f.level === 'Warn'
            ? `El margen operativo ha bajado ${f.n.falls} años seguidos (${f.pct(f.n.latest)} en ${f.s.lastYear}; aviso desde ${f.n.warn}).`
            : `El margen operativo ha bajado ${f.n.falls} años seguidos o más (${f.pct(f.n.latest)} en ${f.s.lastYear}; alerta desde ${f.n.alert}).`,
      why: 'El margen operativo es el resultado operativo dividido por los ingresos: cuánto de cada euro vendido queda tras los costes de llevar el negocio. Varias bajadas seguidas pueden indicar costes al alza o menos poder para fijar precios.'
    },
    'quality-vs-sector': {
      name: 'Rentabilidad frente a su sector',
      sentence: (f: CheckFacts) => {
        const p = f.num(f.n.percentile, 0);
        const peers = f.s.peers === 'all' ? ' (comparada con todas las empresas: su sector es demasiado pequeño)' : '';
        if (f.level === 'Ok') return `Su rentabilidad está en la mitad mejor de su sector (percentil ${p})${peers}.`;
        if (f.level === 'Info')
          return `Su rentabilidad está en torno a la media de su sector (percentil ${p})${peers}.`;
        if (f.level === 'Warn')
          return `Su rentabilidad está en el tercio inferior de su sector (percentil ${p})${peers}.`;
        return `Su rentabilidad está entre el diez por ciento más bajo de su sector (percentil ${p})${peers}.`;
      },
      why: 'La rentabilidad aquí es el resultado operativo entre los activos totales, ordenada como percentil dentro del sector de la empresa (100 es lo mejor). Compara empresas con una economía parecida: un percentil bajo significa que sus rivales sacan más de los mismos activos.'
    },
    'net-debt-ebitda': {
      name: 'Deuda neta sobre EBITDA',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'net-cash') return `Tiene más caja que deuda (caja neta, ${f.s.year}).`;
        if (f.reason === 'ebitda-not-positive')
          return `Tiene deuda neta y su beneficio operativo (EBITDA) no es positivo (${f.s.year}).`;
        const when = `aviso desde ${f.num(f.n.warn, 0)}, alerta por encima de ${f.num(f.n.alert, 0)}`;
        return `Su deuda equivale a ${f.num(f.n.ratio)} años de beneficio operativo, ${f.s.year} (${when}).`;
      },
      why: 'La deuda neta sobre EBITDA son los años de beneficio operativo (antes de amortizaciones) que haría falta para devolver la deuda tras usar la caja. Cuanto más alta, menos margen tiene la empresa si caen los beneficios o suben los tipos de interés.'
    },
    dilution: {
      name: 'Acciones nuevas emitidas',
      sentence: (f: CheckFacts) =>
        `El número de acciones ${f.n.growth < 0 ? 'bajó' : 'subió'} un ${f.pct(Math.abs(f.n.growth))} al año en los últimos ${f.n.years} años (aviso desde el ${f.pct(f.n.warn, 0)}, alerta por encima del ${f.pct(f.n.alert, 0)}).`,
      why: 'La dilución es el crecimiento anual del número de acciones. Cuando una empresa emite acciones nuevas, cada acción existente pasa a ser una porción más pequeña de la empresa.'
    },
    payout: {
      name: 'Dividendo frente al flujo de caja libre',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'no-dividend') return `No pagó dividendo en ${f.s.year}.`;
        if (f.reason === 'fcf-not-positive')
          return `Pagó dividendo en ${f.s.year} con un flujo de caja libre que no fue positivo.`;
        return f.level === 'Alert'
          ? `Pagó más de lo que generó: el ${f.pct(f.n.payout, 0)} de su flujo de caja libre fue a dividendos en ${f.s.year}.`
          : `Pagó el ${f.pct(f.n.payout, 0)} de su flujo de caja libre en dividendos en ${f.s.year} (aviso desde el ${f.pct(f.n.warn, 0)}).`;
      },
      why: 'El pago de dividendo sobre flujo de caja libre es el dividendo pagado dividido por el flujo de caja libre. Por encima del 100 % la empresa paga más de lo que genera, y eso se financia con deuda, con reservas de caja o con menos inversión.'
    },
    'max-drawdown': {
      name: 'Mayor caída',
      sentence: (f: CheckFacts) =>
        `En los ${f.num(f.n.years)} años de histórico guardado llegó a caer un ${f.pct(Math.abs(f.n.drawdown), 0)} desde un máximo. ¿Aguantarías ver tu inversión caer así sin vender?`,
      why: 'La caída máxima es la mayor bajada desde un máximo hasta un mínimo posterior en hasta diez años. Muestra lo mala que fue la peor racha y si se podría aguantar una parecida.'
    },
    volatility: {
      name: 'Volatilidad frente a su región',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `Su precio se mueve ${f.num(f.n.ratio)}× lo que la acción típica de ${f.s.region} (${f.n.peers} acciones), como mucho ${f.num(f.n.warn, 0)}×.`
          : `Su precio se mueve ${f.num(f.n.ratio)}× lo que la acción típica de ${f.s.region} (${f.n.peers} acciones); ${f.level === 'Warn' ? `aviso por encima de ${f.num(f.n.warn, 0)}×` : `alerta por encima de ${f.num(f.n.alert)}×`}.`,
      why: 'La volatilidad mide cuánto sube y baja el precio día a día, expresada en un año. Comparada con la mediana de su región, muestra si esta acción oscila más que una acción típica.'
    },
    'rise-12m': {
      name: 'Subida en 12 meses',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `En los últimos 12 meses su precio cambió ${f.signed(f.n.move)}, menos que la subida del ${f.pct(f.n.warn, 0)} que pediría mirarla con más cuidado.`
          : `Subió un ${f.pct(f.n.move, 0)} en un año: comprueba que no la eliges solo por la subida.`,
      why: 'Una subida grande en doce meses puede significar que el precio ha ido por delante de los resultados de la empresa, y elegir una acción solo por su subida es un error frecuente. Es un recordatorio para comprobar por qué interesa la acción, no una predicción.'
    },
    'fall-12m': {
      name: 'Caída en 12 meses',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `En los últimos 12 meses su precio cambió ${f.signed(f.n.move)}, sin una caída del ${f.pct(f.n.warn, 0)} o más.`
          : `Cayó un ${f.pct(Math.abs(f.n.move), 0)} en un año: comprueba por qué cayó.`,
      why: 'Una caída grande en doce meses puede reflejar un problema real o una reacción excesiva, y el precio por sí solo no dice cuál. Es un recordatorio para averiguar por qué cayó.'
    },
    'report-age': {
      name: 'Antigüedad del último informe anual',
      sentence: (f: CheckFacts) => {
        const age = `${f.num(f.n.months)} meses`;
        const from =
          f.s.basis === 'filed'
            ? `presentado el ${f.date(f.s.date)}`
            : `ejercicio cerrado el ${f.date(f.s.date)}, aproximado`;
        return f.level === 'Ok'
          ? `El último informe anual (ejercicio ${f.n.fiscalYear}) tiene ${age} (${from}).`
          : `El último informe anual (ejercicio ${f.n.fiscalYear}) tiene ${age} (${from}; ${f.level === 'Warn' ? `aviso desde ${f.n.warn}` : `alerta pasados ${f.n.alert}`} meses).`;
      },
      why: 'Las cuentas describen el pasado: cuanto más antiguo es el último informe anual, más puede haber cambiado la empresa desde entonces. Los informes oficiales se fechan por su día de presentación; los de Yahoo, por el cierre del ejercicio, así que su antigüedad es aproximada.'
    },
    'price-age': {
      name: 'Antigüedad del precio',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'no-price') return 'No hay precio.';
        if (f.level === 'Ok') return `El precio es del ${f.date(f.s.date)}: la última sesión o la anterior.`;
        return f.level === 'Warn'
          ? `El precio tiene ${f.n.days} días (${f.date(f.s.date)}).`
          : `El precio tiene ${f.n.days} días (${f.date(f.s.date)}; alerta pasados ${f.n.alert}).`;
      },
      why: 'Un precio antiguo hace que las cifras construidas sobre él (valoración, rentabilidad, movimientos) describan un mercado que ya ha cambiado. Un precio de la última sesión o de la anterior es suficientemente actual para esto.'
    },
    origin: {
      name: 'Origen de los datos',
      sentence: () => '',
      why: 'De dónde sale una cifra y cómo se construyó cambia cuánto se puede confiar en ella: una fuente de uso personal no es un informe oficial, y las cifras derivadas o deducidas son estimaciones hechas con otras. Un mapa de sectores provisional puede situar a una empresa entre rivales equivocados.'
    }
  }
};
