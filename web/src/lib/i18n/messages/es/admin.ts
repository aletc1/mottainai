import type { Messages } from '../types';

export const admin: Messages['admin'] = {
  title: 'Administración',
  tabs: {
    families: 'Familias',
    market: 'Datos de mercado',
    accounts: 'Cuentas de empresas',
    funnel: 'Embudo semanal'
  },
  create: {
    title: 'Crear una familia',
    description:
      'Una familia es una unidad independiente: todas las personas que la forman ven los mismos datos. Hazte Propietario tú, o créala e invita a quien lo será.',
    familyName: 'Nombre de la familia',
    owner: 'Propietario',
    inviteOwner: 'Invitar a alguien como Propietario',
    me: 'Yo',
    meUnavailable: ' (ya perteneces a una familia)',
    submit: 'Crear familia',
    wasCreated: 'se ha creado',
    sendLink: '. Envía el enlace de abajo a quien será su Propietario.',
    youAreOwner: ' y eres su Propietario.',
    revoke: 'Revocar esta invitación'
  },
  families: {
    title: 'Familias',
    description: 'Solo nombres y recuentos.',
    none: 'Todavía no hay familias.',
    created: (date) => `creada el ${date}`,
    members: (n) => (n === 1 ? '1 miembro' : `${n} miembros`),
    pending: (n) => (n === 1 ? '1 pendiente' : `${n} pendientes`)
  }
};
