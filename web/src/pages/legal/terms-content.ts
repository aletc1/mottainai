import type { LegalDocumentContent } from './legal-types';

/** The terms of use, in English and Spanish. Like the privacy notice, it holds no personal data of the operator: the repository is public. */
export const termsContent: LegalDocumentContent = {
  en: {
    title: 'Terms of use',
    updated: 'Last updated: 13 December 2026',
    intro:
      'These terms apply to Mottainai, a private family-finance application. It is for authorised personal use only: it is not a commercial service, it is not public, and it is not offered to anyone outside the family of the person who runs it.',
    sections: [
      {
        heading: 'What this is',
        paragraphs: [
          'Mottainai lets the members of one family see their bank accounts and transactions together. The person who runs the application (the "operator") does so privately, without charge and without any business purpose. Using it means accepting these terms.'
        ]
      },
      {
        heading: 'Who may use it',
        items: [
          'Only people invited by the operator or by a family owner. There is no public sign-up, and an invitation works once.',
          'You sign in with your own Google or Microsoft account and must not let anyone else use your access.',
          'You may connect only bank accounts that are your own or that you are entitled to connect, and only with the consent of their holders.'
        ]
      },
      {
        heading: 'Bank connections',
        paragraphs: [
          'Banks are connected through Enable Banking, a licensed account-information provider, using the consent you give at your bank. Access is read-only: the application cannot make payments or move money. Your bank limits how long a consent lasts and you must renew it when it ends. You can withdraw it at any time at your bank or by disconnecting the bank in the application.'
        ]
      },
      {
        heading: 'Connecting an AI assistant',
        paragraphs: [
          'You may connect an AI assistant such as Claude to the data of your family from Account → Connected apps once you have consented. It acts with your access and can read and propose changes to how movements are classified; changes are drafts that you review and can undo, and it cannot connect banks, manage members or delete data. You are responsible for what you ask it to do. You can disconnect it at any time, which ends its access at once.'
        ]
      },
      {
        heading: 'Acceptable use',
        items: [
          'Do not use the application for anything unlawful, commercial or for the benefit of people outside your family.',
          'Do not try to access data of another family, to bypass the security of the application, or to overload it.',
          'Do not resell, publish or share the data of the application with third parties, except as you are entitled to by law.'
        ]
      },
      {
        heading: 'No financial advice, and accuracy',
        paragraphs: [
          "The application organises information that banks provide. Categories and totals are automatic and can be wrong or incomplete, and banks can send late, duplicated or changed data. It is not financial, tax or legal advice: check important figures against your bank's own statements."
        ]
      },
      {
        heading: 'Availability and liability',
        paragraphs: [
          'The application is provided free of charge, "as is", without any guarantee of availability, accuracy or fitness for a particular purpose, and it can change or stop at any time. To the extent the law allows, the operator is not liable for losses that arise from using it or from not being able to use it. Nothing in these terms excludes a liability that cannot be excluded by law or limits rights that the law gives you as a consumer.'
        ]
      },
      {
        heading: 'Personal data',
        paragraphs: ['How data is handled is explained in the privacy notice.']
      },
      {
        heading: 'Ending use',
        paragraphs: [
          'You can stop using the application at any time and ask for your data to be deleted. The operator can remove access, for example if these terms are broken or the application is closed.'
        ]
      },
      {
        heading: 'Changes and governing law',
        paragraphs: [
          'These terms may change; the date above shows the latest version, and continuing to use the application after a change means accepting it. They are governed by Spanish law, and the Spanish courts are competent, without prejudice to any mandatory consumer rules that say otherwise.'
        ]
      }
    ]
  },
  es: {
    title: 'Condiciones de uso',
    updated: 'Última actualización: 13 de diciembre de 2026',
    intro:
      'Estas condiciones se aplican a Mottainai, una aplicación privada de finanzas familiares. Es solo para uso personal autorizado: no es un servicio comercial, no es público y no se ofrece a nadie fuera de la familia de la persona que la gestiona.',
    sections: [
      {
        heading: 'Qué es',
        paragraphs: [
          'Mottainai permite a los miembros de una familia ver juntos sus cuentas bancarias y movimientos. La persona que gestiona la aplicación (el «operador») lo hace a título privado, sin cobrar y sin fin comercial. Usarla supone aceptar estas condiciones.'
        ]
      },
      {
        heading: 'Quién puede usarla',
        items: [
          'Solo las personas invitadas por el operador o por el titular de una familia. No hay registro público y cada invitación sirve una sola vez.',
          'Inicias sesión con tu propia cuenta de Google o Microsoft y no debes dejar que nadie más use tu acceso.',
          'Solo puedes conectar cuentas bancarias que sean tuyas o que tengas derecho a conectar, y solo con el consentimiento de sus titulares.'
        ]
      },
      {
        heading: 'Conexiones bancarias',
        paragraphs: [
          'Los bancos se conectan mediante Enable Banking, un proveedor autorizado de servicios de información sobre cuentas, con el consentimiento que das en tu banco. El acceso es de solo lectura: la aplicación no puede hacer pagos ni mover dinero. Tu banco limita cuánto dura un consentimiento y debes renovarlo cuando termine. Puedes retirarlo en cualquier momento en tu banco o desconectando el banco en la aplicación.'
        ]
      },
      {
        heading: 'Conectar un asistente de IA',
        paragraphs: [
          'Puedes conectar un asistente de IA como Claude a los datos de tu familia desde Cuenta → Connected apps (aplicaciones conectadas) una vez que hayas dado tu consentimiento. Actúa con tu acceso y puede leer y proponer cambios en la clasificación de los movimientos; los cambios son borradores que revisas y puedes deshacer, y no puede conectar bancos, gestionar miembros ni borrar datos. Eres responsable de lo que le pidas que haga. Puedes desconectarlo en cualquier momento, lo que termina su acceso al instante.'
        ]
      },
      {
        heading: 'Uso aceptable',
        items: [
          'No uses la aplicación para nada ilícito, comercial o en beneficio de personas ajenas a tu familia.',
          'No intentes acceder a datos de otra familia, eludir la seguridad de la aplicación ni sobrecargarla.',
          'No revendas, publiques ni compartas los datos de la aplicación con terceros, salvo en lo que la ley te permita.'
        ]
      },
      {
        heading: 'Sin asesoramiento financiero y exactitud',
        paragraphs: [
          'La aplicación organiza información que facilitan los bancos. Las categorías y los totales son automáticos y pueden ser erróneos o incompletos, y los bancos pueden enviar datos tardíos, duplicados o modificados. No es asesoramiento financiero, fiscal ni jurídico: contrasta las cifras importantes con los extractos de tu banco.'
        ]
      },
      {
        heading: 'Disponibilidad y responsabilidad',
        paragraphs: [
          'La aplicación se ofrece gratis, «tal cual», sin garantía de disponibilidad, exactitud ni idoneidad para un fin concreto, y puede cambiar o dejar de funcionar en cualquier momento. En la medida en que la ley lo permita, el operador no responde de las pérdidas derivadas de usarla o de no poder usarla. Nada de estas condiciones excluye una responsabilidad que no pueda excluirse por ley ni limita los derechos que la ley te reconoce como consumidor.'
        ]
      },
      {
        heading: 'Datos personales',
        paragraphs: ['El tratamiento de los datos se explica en el aviso de privacidad.']
      },
      {
        heading: 'Dejar de usarla',
        paragraphs: [
          'Puedes dejar de usar la aplicación en cualquier momento y pedir que se borren tus datos. El operador puede retirar el acceso, por ejemplo si se incumplen estas condiciones o si se cierra la aplicación.'
        ]
      },
      {
        heading: 'Cambios y ley aplicable',
        paragraphs: [
          'Estas condiciones pueden cambiar; la fecha de arriba indica la última versión, y seguir usando la aplicación tras un cambio supone aceptarlo. Se rigen por la ley española y son competentes los tribunales españoles, sin perjuicio de las normas imperativas de consumo que dispongan otra cosa.'
        ]
      }
    ]
  }
};
