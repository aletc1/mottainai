import type { Messages } from '../types';
import type { CheckFacts } from '@/pages/market/checks/check-facts';

const span = (f: CheckFacts) => `${f.s.firstYear}–${f.s.lastYear}`;
const bound = (f: CheckFacts) => (f.level === 'Ok' ? 'al menos' : 'por debajo de');

/** La lista de comprobación a largo plazo (INV-7b): el filtro inicial de nueve criterios y las trece preguntas del método. Cuenta, no califica: lo que falta nunca se cuenta como cumplido. */
export const checklist: Messages['market']['checks']['checklist'] = {
  tab: 'Lista a largo plazo',
  byQuestion: 'Por pregunta',
  tabsLabel: 'Cómo leer las comprobaciones',
  intro:
    'Un método para estudiar una empresa que se piensa mantener durante años: primero un filtro exigente para decidir qué merece estudio, luego trece preguntas. La aplicación responde las que son cifras; las demás son para ti, o para Claude. Nada de esto dice qué hacer.',
  key: {
    title: 'Cinco indicadores clave',
    names: {
      roic: 'ROIC',
      eps: 'Crecimiento del beneficio por acción',
      fcf: 'Crecimiento del flujo de caja libre por acción',
      debt: 'Deuda neta / EBITDA',
      price: 'Precio que pagas'
    },
    noData: 'Sin datos',
    notApplicable: 'No aplica',
    notPositive: 'no positivo',
    perYear: (value) => `${value} al año`,
    netCash: 'caja neta',
    ebitdaNotPositive: 'EBITDA no positivo',
    taxAssumed: 'impuestos supuestos',
    pe: (value) => `PER ${value}`,
    pFcf: (value) => `P/FCF ${value}`
  },
  screen: {
    title: 'Filtro inicial',
    intro:
      'Nueve criterios exigentes para reducir las empresas que merece la pena estudiar. Muchas buenas empresas no lo pasan, y un criterio no cumplido no es una alerta.',
    summary: (c) =>
      [
        `Cumple ${c.met} de ${c.met + c.notMet + c.noData + c.notApplicable}`,
        ...(c.notMet > 0 ? [`${c.notMet} no ${c.notMet === 1 ? 'cumplido' : 'cumplidos'}`] : []),
        ...(c.noData > 0 ? [`${c.noData} sin datos`] : []),
        ...(c.notApplicable > 0 ? [`${c.notApplicable} ${c.notApplicable === 1 ? 'no aplica' : 'no aplican'}`] : [])
      ].join(' · '),
    none: 'El filtro inicial aún no se ha calculado para esta acción.',
    computed: (when) => `calculado el ${when}`,
    outcomes: { Met: 'Cumple', NotMet: 'No cumple', NoData: 'Sin datos', NotApplicable: 'No aplica' },
    criteria: {
      'market-cap': {
        name: 'Capitalización bursátil',
        sentence: (f: CheckFacts) =>
          `Capitalización bursátil: ${f.num(f.n.value / 1e6, 0)} millones de dólares, ${bound(f)} ${f.num(f.n.threshold / 1e6, 0)} millones.`
      },
      'revenue-cagr': {
        name: 'Crecimiento de los ingresos',
        sentence: (f: CheckFacts) =>
          f.n.value === undefined
            ? 'Los ingresos no eran positivos al final del periodo, así que su crecimiento no llega a la línea.'
            : `Los ingresos crecieron un ${f.pct(f.n.value)} al año (${span(f)}), ${bound(f)} el ${f.pct(f.n.threshold, 0)}.`
      },
      'eps-cagr': {
        name: 'Crecimiento del beneficio por acción',
        sentence: (f: CheckFacts) =>
          f.n.value === undefined
            ? 'El beneficio por acción no era positivo al final del periodo, así que su crecimiento no llega a la línea.'
            : `El beneficio por acción creció un ${f.pct(f.n.value)} al año (${span(f)}), ${bound(f)} el ${f.pct(f.n.threshold, 0)}.`
      },
      roic: {
        name: 'Rentabilidad del capital invertido',
        sentence: (f: CheckFacts) =>
          `El ROIC fue del ${f.pct(f.n.value)} en ${f.s.year}${f.s.taxBasis === 'notional' ? ', con un tipo de impuestos supuesto' : ''}, ${bound(f)} el ${f.pct(f.n.threshold, 0)}.`
      },
      roe: {
        name: 'Rentabilidad sobre fondos propios',
        sentence: (f: CheckFacts) =>
          `El ROE fue del ${f.pct(f.n.value)} en ${f.s.year}, ${bound(f)} el ${f.pct(f.n.threshold, 0)}.`
      },
      'net-margin': {
        name: 'Margen neto',
        sentence: (f: CheckFacts) =>
          `El margen neto fue del ${f.pct(f.n.value)} en ${f.s.year}, ${bound(f)} el ${f.pct(f.n.threshold, 0)}.`
      },
      'net-debt-ebitda': {
        name: 'Deuda neta sobre EBITDA',
        sentence: (f: CheckFacts) => {
          if (f.reason === 'net-cash') return 'Tiene más caja que deuda (caja neta).';
          if (f.n.value === undefined) return 'Tiene deuda neta y un EBITDA que no es positivo.';
          return `La deuda neta es ${f.num(f.n.value)} veces el EBITDA, ${f.level === 'Ok' ? 'por debajo de' : 'no por debajo de'} ${f.num(f.n.threshold, 0)}.`;
        }
      },
      'fcf-positive': {
        name: 'Flujo de caja libre',
        sentence: (f: CheckFacts) =>
          `El flujo de caja libre ${f.level === 'Ok' ? 'fue positivo' : 'no fue positivo'} en ${f.s.year}.`
      },
      'pe-band': {
        name: 'PER',
        sentence: (f: CheckFacts) =>
          `El PER es ${f.num(f.n.value)}, ${f.level === 'Ok' ? 'dentro de' : 'fuera de'} la banda de ${f.num(f.n.low, 0)} a ${f.num(f.n.high, 0)}.`
      }
    }
  },
  items: {
    title: 'Las trece preguntas',
    intro:
      'Cada pregunta enumera las comprobaciones que la responden, con sus marcas. Una pregunta no tiene marca propia.',
    forYou: 'Esta es para que la respondas tú: no se guarda nada sobre ella.',
    claudeFrom: (date) => `La parte de Claude sale del análisis guardado el ${date}.`,
    claudeOld: 'Ese análisis tiene más de 90 días: pídele a Claude que lo actualice.',
    claudePart: 'La parte de Claude',
    notAnalysed: 'Aún no analizada.',
    askClaude: 'Aún no analizada. Pídeselo a Claude, que puede leer el informe:',
    claudeMarks: {
      evidence: 'Claude ve indicios de ello',
      concern: 'Claude ve una preocupación',
      unclear: 'Claude lo ve poco claro'
    },
    noLines: 'Ninguna comprobación responde esta pregunta.',
    marks: 'Marcas de sus comprobaciones',
    list: {
      'business-model': {
        title: 'Entiendo cómo gana dinero.',
        hint: 'Una prueba útil: explica en dos frases cuál es su producto, quién lo paga y por qué.'
      },
      revenue: { title: 'Sus ingresos crecen de forma sostenida.' },
      eps: { title: 'Su beneficio por acción crece.' },
      fcf: { title: 'Genera flujo de caja libre.' },
      roic: { title: 'Tiene un buen ROIC durante varios años.' },
      debt: { title: 'Su deuda es manejable.' },
      margins: { title: 'Mantiene o mejora sus márgenes.' },
      moat: { title: 'Tiene ventajas competitivas duraderas.' },
      runway: { title: 'Tiene oportunidades para seguir creciendo.' },
      capital: { title: 'Sus directivos utilizan bien el capital.' },
      valuation: { title: 'Su valoración actual es razonable.' },
      risks: { title: 'Conozco los riesgos que podrían perjudicar al negocio.' },
      'ten-years': {
        title: 'Estaría dispuesto a mantenerla diez años mientras se mantengan los motivos por los que invertí.',
        hint: 'Escribe por qué la tendrías, para comprobar más adelante si esos motivos siguen en pie.'
      }
    }
  },
  notes: [
    'Las bandas de referencia son orientativas: cada sector es distinto y no sirven para bancos ni aseguradoras.',
    'Un criterio no cumplido es un hecho de la empresa, no una alerta. El filtro es exigente a propósito y deja fuera a algunas buenas empresas.',
    'Incluso un análisis excelente puede equivocarse. Diversificar ayuda a reducir ese riesgo, aunque nunca lo elimina.'
  ]
};
