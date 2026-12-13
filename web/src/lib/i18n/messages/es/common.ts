import type { Messages } from '../types';

export const common: Messages['common'] = {
  close: 'Cerrar',
  copy: 'Copiar',
  copied: 'Copiado',
  language: 'Language / Idioma',
  invitationLink: 'Enlace de invitación',
  invitationLinkNotice: 'Envía este enlace a la persona que invitas. Solo se muestra ahora.',
  singleUseUntil: (date) => `De un solo uso. Válido hasta ${date}.`,
  serverUnreachableTitle: 'No se puede contactar con el servidor',
  serverUnreachableBody: 'Comprueba tu conexión y vuelve a cargar la página.',
  legal: 'Legal',
  privacy: 'Privacidad',
  terms: 'Condiciones',
  ago: {
    never: 'nunca',
    justNow: 'ahora mismo',
    minutes: (n) => `hace ${n} min`,
    hours: (n) => `hace ${n} h`,
    days: (n) => `hace ${n} d`
  }
};
