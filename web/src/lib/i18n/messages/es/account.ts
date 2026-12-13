import type { Messages } from '../types';

export const account: Messages['account'] = {
  title: 'Cuenta',
  you: 'Tú',
  noEmail: 'Sin e-mail',
  platformAdmin: 'Administrador de la plataforma',
  roles: { Member: 'Miembro', Owner: 'Propietario' },
  ofFamily: (name) => ` de ${name}`,
  signIn: {
    title: 'Métodos de inicio de sesión',
    description:
      'Puedes usar cualquiera de estos para iniciar sesión. Vincula el otro como respaldo: si pierdes el acceso a uno, el otro sigue funcionando. Un método solo se puede vincular con la sesión iniciada.',
    linked: 'Vinculado',
    unlink: 'Desvincular',
    link: (provider) => `Vincular ${provider}`,
    onlyMethod: 'El único método no se puede desvincular.'
  },
  devices: {
    title: 'Dispositivos',
    description: 'Cierra tu sesión en todas partes, también en este dispositivo. Úsalo si has perdido un móvil.',
    signOutAll: 'Cerrar sesión en todos los dispositivos'
  }
};
