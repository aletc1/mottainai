import type { Messages } from '../types';

export const members: Messages['members'] = {
  title: 'Miembros',
  roles: { Member: 'Miembro', Owner: 'Propietario' },
  list: {
    title: 'Miembros',
    description:
      'Todas las personas de esta lista ven todos los datos de la familia. Solo los Propietarios gestionan los miembros y las invitaciones.',
    fallbackName: 'Miembro',
    you: '(tú)',
    meta: (email, providers, since) =>
      `${email ?? 'sin e-mail'} · ${providers || 'sin método de inicio de sesión'} · desde el ${since}`,
    roleOf: (name) => `Rol de ${name ?? 'miembro'}`,
    confirmRemoval: 'Confirmar la eliminación',
    remove: 'Eliminar'
  },
  form: {
    title: 'Invitar a alguien',
    description:
      'Inicia sesión con Google o Microsoft mediante un enlace de un solo uso, válido durante 72 horas. El e-mail es solo un recordatorio de para quién es.',
    email: 'E-mail (opcional)',
    emailPlaceholder: 'nombre@ejemplo.com',
    role: 'Rol',
    createLink: 'Crear enlace'
  },
  invitations: {
    title: 'Invitaciones',
    description:
      'Los enlaces no se guardan en ningún sitio, así que no se pueden volver a mostrar. Revoca uno para que deje de funcionar.',
    dates: (created, expires) => `Creada el ${created} · válida hasta el ${expires}`,
    states: { Pending: 'Pendiente', Accepted: 'Aceptada', Revoked: 'Revocada', Expired: 'Caducada' },
    revoke: 'Revocar'
  }
};
