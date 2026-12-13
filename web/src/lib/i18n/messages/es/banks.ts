import type { Messages } from '../types';

export const banks: Messages['banks'] = {
  list: {
    title: 'Conexiones bancarias',
    connect: 'Conectar un banco',
    empty: 'Todavía no hay ningún banco conectado.',
    summary: (owner, mine, connector, accounts) =>
      `${owner ?? 'Un miembro'}${mine ? ' (tú)' : ''} · a través de ${connector} · ${accounts} ${accounts === 1 ? 'cuenta' : 'cuentas'}`,
    consentUntil: (date) => `consentimiento hasta el ${date}`
  },
  import: {
    importing: 'Importando…',
    failed: 'La última importación falló',
    partial: (ago) => `Última importación ${ago} (han fallado algunas cuentas)`,
    last: (ago) => `Última importación ${ago}`,
    never: 'Aún no se ha importado'
  },
  status: {
    active: 'Activa',
    expiresIn: (days) => `Caduca en ${days} d`,
    rateLimited: (time) => `Límite de peticiones, reintento a las ${time}`,
    other: { Expired: 'Caducada', Revoked: 'Revocada', Error: 'Error' }
  },
  actions: {
    syncNow: 'Sincronizar ahora',
    importing: 'Importando…',
    reconnect: 'Reconectar',
    revoke: 'Revocar',
    revokeNotice:
      'Esto termina el consentimiento en el banco. Lo importado se conserva, pero no llegará nada nuevo hasta que vuelvas a conectar.',
    revokeConnection: 'Revocar la conexión',
    cancel: 'Cancelar'
  },
  connection: {
    via: (owner, connector) => `${owner ?? 'Un miembro'} · a través de ${connector}`,
    accountFallback: 'Cuenta',
    startedAgo: (ago) => `iniciada ${ago}`,
    finishedAt: (when) => `terminada el ${when}`,
    runStatus: {
      Queued: 'En cola',
      Running: 'En curso',
      Succeeded: 'Correcta',
      Failed: 'Fallida',
      Partial: 'Parcial'
    },
    trigger: {
      Callback: 'Al conectar',
      Scheduled: 'Programada',
      Manual: 'Manual',
      Retry: 'Reintento'
    },
    kind: {
      Current: 'Corriente',
      Card: 'Tarjeta',
      Savings: 'Ahorro',
      Other: 'Otra'
    },
    columns: {
      account: 'Cuenta',
      status: 'Estado',
      new: 'Nuevos',
      updated: 'Actualizados',
      skipped: 'Omitidos',
      reconciled: 'Conciliados',
      cancelled: 'Cancelados',
      missing: 'Ausentes',
      history: 'Historial'
    },
    accountsTitle: 'Cuentas',
    accountsDescription:
      'Ponles nombre e indica quién es el titular de cada una. Una cuenta inactiva no se importa ni cuenta.',
    noAccounts: 'El banco no ha compartido ninguna cuenta.',
    edit: 'Editar',
    importedThroughBefore: 'Esta cuenta ya se importa a través de',
    importedThroughLink: (owner) => `la conexión de ${owner ?? 'otro miembro'}`,
    importedThroughAfter: ', así que no se importa otra vez y nada se cuenta dos veces.',
    allAccounts: 'Todas las cuentas',
    importsTitle: 'Importaciones',
    importsDescription: 'La primera importación trae todo el historial que da el banco.',
    noImports: 'Todavía no hay ninguna importación.'
  },
  connect: {
    title: 'Conectar un banco',
    needConnector: 'Necesitas un conector activo propio antes de conectar un banco.',
    createConnector: 'Crear un conector',
    bankTitle: 'Banco',
    bankDescription:
      'Iniciarás sesión en tu banco, que te pedirá confirmar que compartes tus cuentas. Nunca vemos la contraseña de tu banco.',
    connector: 'Conector',
    connectorOption: (name, free) => `${name} — ${free} ${free === 1 ? 'libre' : 'libres'}`,
    country: 'País',
    search: 'Buscar',
    personal: 'Personal',
    business: 'Empresa',
    noMatch: 'Ningún banco coincide.',
    alreadyConnected: (bank, connector) =>
      `Ya conectaste ${bank} a través de ${connector}. Reconéctalo en lugar de crear una segunda conexión.`,
    reconnect: 'Reconectar',
    continueTo: (bank) => `Continuar a ${bank}`,
    consentNote:
      'El consentimiento vale el máximo tiempo que permite el banco; se te pedirá reconectar antes de que termine.'
  },
  finish: {
    title: 'Terminando la conexión bancaria',
    description: 'No cierres esta página.',
    back: 'Volver a las conexiones bancarias'
  }
};
