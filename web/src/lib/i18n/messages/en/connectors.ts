export const connectors = {
  list: {
    title: 'Connectors',
    newConnector: 'New connector',
    intro:
      'A connector is your own Enable Banking application: the key that proves to the banks it is you stays in our key vault and never leaves it. Everyone in the family sees all connectors; you connect banks only through your own.',
    empty: 'There are no connectors yet.',
    status: {
      PendingKey: 'Key pending',
      PendingValidation: 'Pending validation',
      Active: 'Active',
      Deleted: 'Deleted'
    },
    ownerLine: (owner: string | null, mine: boolean, created: string) =>
      `Owner ${owner ?? 'unknown'}${mine ? ' (you)' : ''} · created ${created}`,
    usage: (used: number, capacity: number, connections: number) =>
      `${used} / ${capacity} accounts · ${connections} bank connection${connections === 1 ? '' : 's'}`,
    continueSetup: 'Continue setup',
    delete: 'Delete',
    deleteNotice: (connections: number) =>
      `This revokes ${connections} bank connection${connections === 1 ? '' : 's'} and deletes the connector key. It cannot be undone.`,
    keepData: 'Keep the imported data',
    deleteData: 'Delete the imported data too (accounts and movements)',
    deleteConnector: 'Delete connector',
    cancel: 'Cancel'
  },
  wizard: {
    title: 'New connector',
    stepsLabel: 'Steps',
    steps: ['Name and capacity', 'Key', 'Enable Banking', 'Application ID'],
    name: {
      title: 'Name and capacity',
      description:
        'The capacity is how many bank accounts the connector may read (Enable Banking limits it per application).',
      nameLabel: 'Name',
      capacityLabel: 'Capacity',
      continue: 'Continue'
    },
    key: {
      title: 'Key',
      description:
        'The key proves to the banks that requests come from you. We recommend generating it in our vault: it can never be read back, not even by us.',
      generate: 'Generate the key in our vault (recommended)',
      alreadyHave: 'I already have a private key',
      uploadNotice:
        'Upload the private key (PEM) you already registered in Enable Banking. It is kept in the vault and the file is not stored anywhere else.',
      fileLabel: 'Private key file',
      import: 'Import the key'
    },
    instructions: {
      title: 'Register the connector in Enable Banking',
      description: 'Do this once in the Enable Banking Control Panel.',
      download: 'Download the public certificate of this connector.',
      downloadButton: 'Download certificate (.pem)',
      createBefore: 'Sign in at the Enable Banking Control Panel, create a new ',
      createEmphasis: 'production',
      createAfter: ' application and choose “upload your own public key”. Upload the file you just downloaded.',
      redirects: 'Add these redirect URLs exactly as they are:',
      redirectLabel: 'Redirect URL',
      activate: 'Activate the application. Enable Banking then shows its Application ID: you paste it in the next step.'
    },
    application: {
      title: 'Application ID',
      description: 'We check it with Enable Banking, signing the request with the connector key.',
      label: 'Application ID',
      validate: 'Validate'
    },
    done: {
      activeAfter: ' is active: Enable Banking accepted the application and the redirect URL is registered.',
      connectBank: 'Connect a bank',
      back: 'Back to connectors'
    },
    notYours: 'That connector is not yours or does not exist.'
  }
};
