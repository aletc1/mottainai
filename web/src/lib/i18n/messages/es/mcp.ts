import type { Messages } from '../types';

export const mcp: Messages['mcp'] = {
  scopeLabels: {
    'finance.read': 'Lee los datos financieros de tu familia',
    'finance.write': 'Cambia categorías, etiquetas y reglas',
    'market.read': 'Lee información de mercado (precios, histórico, riesgo, descripciones)',
    'investment.write': 'Guarda análisis de inversión para tu familia'
  },
  connectedApps: {
    title: 'Aplicaciones conectadas',
    description:
      'Aplicaciones que has conectado a los datos de tu familia. Al desconectar una, deja de tener acceso al instante; tendría que volver a pedírtelo para recuperarlo.',
    unverified: 'Sin verificar',
    meta: (host, connectedAt, lastUsedAt) =>
      `${host ? `${host} · ` : ''}conectada el ${connectedAt}${lastUsedAt ? ` · última actividad el ${lastUsedAt}` : ''}`,
    disconnect: 'Desconectar'
  },
  consent: {
    scopes: {
      'finance.read': {
        title: 'Leer los datos financieros de tu familia',
        detail: 'Movimientos, cuentas, categorías, etiquetas, reglas y totales.'
      },
      'finance.write': {
        title: 'Cambiar cómo se clasifica',
        detail:
          'Crear categorías, etiquetas y reglas y reclasificar movimientos. Cada cambio es un borrador que puedes revisar antes y que se puede deshacer.'
      },
      'market.read': {
        title: 'Leer información de mercado',
        detail:
          'Precios, histórico, cifras de riesgo y descripciones de acciones, fondos y otros activos, y los análisis que guardó tu familia.'
      },
      'investment.write': {
        title: 'Guardar análisis de inversión para tu familia',
        detail:
          'Claude puede guardar su análisis escrito de un activo, que los dos veréis en la ficha del activo. Puedes borrarlo allí. Necesita la información de mercado.'
      }
    },
    connect: (asker) => `¿Conectar ${asker}?`,
    actsForBefore: 'Actuará en nombre de ',
    actsForAfter: ', con tu mismo acceso.',
    unverifiedTitle: 'Aplicación sin verificar',
    callsItself: (name) => `Se hace llamar «${name}», pero Mottainai no puede comprobarlo.`,
    identifiedByBefore: 'Se identifica como ',
    identifiedByAfter: '.',
    registeredBefore: 'Se registró sola de forma automática. Continúa solo si lo has iniciado desde ',
    registeredAfter: '.',
    sentBackBefore: 'Volverás a ',
    sentBackAfter: '.',
    staysConnected:
      'Seguirá conectada hasta que la quites en Cuenta → Aplicaciones conectadas, o tras 14 días sin usarse.',
    cancel: 'Cancelar',
    allow: 'Permitir'
  }
};
