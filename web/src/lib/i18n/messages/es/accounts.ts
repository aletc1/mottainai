import type { Messages } from '../types';

export const accounts: Messages['accounts'] = {
  title: 'Cuentas',
  noHolderYet: 'Sin titular todavía',
  jointAccounts: 'Cuentas conjuntas',
  member: 'Miembro',
  inactive: 'Inactiva',
  noIban: 'sin IBAN',
  noBalanceYet: 'Todavía sin saldo',
  owed: 'adeudado',
  lastImport: (ago) => `última importación ${ago}`,
  monthlySummary: 'Resumen mensual',
  edit: 'Editar',
  movements: 'Movimientos',
  connection: 'Conexión',
  kinds: {
    Current: 'Corriente',
    Card: 'Tarjeta',
    Savings: 'Ahorro',
    Other: 'Otra'
  },
  connectionStatus: {
    Active: 'Conectada',
    Expiring: 'El acceso caduca pronto',
    ExpiringSoon: 'El acceso caduca muy pronto',
    Expired: 'Acceso caducado',
    Revoked: 'Acceso revocado',
    Error: 'La sincronización falla',
    RateLimited: 'Esperando al banco'
  },
  empty: {
    before: 'Todavía no hay cuentas.',
    connect: 'Conecta un banco',
    after: 'para importarlas.'
  },
  totalBalance: 'Saldo total',
  totalIn: (currency) => `Total en ${currency}`,
  totalNote: (accounts) =>
    `${accounts === 1 ? '1 cuenta' : `${accounts} cuentas`} · los saldos que informan los propios bancos; las tarjetas con deuda lo reducen`,
  editor: {
    name: 'Nombre',
    holder: 'Titular',
    choose: 'Elige…',
    me: 'Yo',
    member: 'Miembro',
    joint: 'Conjunta (50 % cada uno)',
    custom: 'Reparto personalizado (sin cambios)',
    type: 'Tipo',
    active: 'Activa (se importa y se cuenta)',
    save: 'Guardar',
    cancel: 'Cancelar'
  },
  summary: {
    month: 'Mes',
    bookedMovements: 'Movimientos contabilizados',
    pendingExtra: (n) => ` (+${n} ${n === 1 ? 'pendiente' : 'pendientes'})`,
    firstLast: 'Primera – última fecha',
    net: 'Neto',
    credits: 'Abonos',
    debits: 'Cargos',
    pendingNotInTotals: 'Pendientes, no incluidos en los totales',
    imported: (booked, range) =>
      `Importados en total: ${booked === 1 ? '1 movimiento contabilizado' : `${booked} movimientos contabilizados`}${
        range ? `, del ${range.from} al ${range.to}` : ''
      }.`
  },
  attention: {
    label: 'Requiere tu atención',
    aBank: 'Un banco',
    reconnect: (bank) => `${bank} necesita volver a conectarse`,
    reconnectAction: 'Volver a conectar',
    expiring: (bank, days) => `El acceso a ${bank} caduca en ${days === 1 ? '1 día' : `${days} días`}`,
    renewAction: 'Renovar el acceso',
    failing: (bank, attempts, code) =>
      `${bank} no se ha sincronizado en ${
        attempts === null ? 'varios intentos' : attempts === 1 ? '1 intento' : `${attempts} intentos`
      }${code ? ` (${code})` : ''}`,
    failingAction: 'Ver detalles',
    review: (n) => (n === 1 ? 'El banco ya no informa de 1 movimiento' : `El banco ya no informa de ${n} movimientos`),
    reviewAction: 'Revisar'
  }
};
