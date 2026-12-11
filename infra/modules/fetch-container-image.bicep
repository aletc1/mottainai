// Reads the containers of an app that already exists, so that re-provisioning keeps the image azd deployed.
// It has to be a module of its own: reading the app from the module that declares it makes ARM see the app depend on itself.

param name string
param exists bool

resource existingApp 'Microsoft.App/containerApps@2025-01-01' existing = if (exists) {
  name: name
}

// existingApp is only evaluated when exists is true, so the null warning does not apply.
#disable-next-line BCP318
output containers array = exists ? existingApp.properties.template.containers : []
