module.exports = {
  schemaFile: 'http://localhost:5000/swagger/v1/swagger.json',
  apiFile: './app/store/baseApi.ts',
  apiImport: 'baseApi',
  outputFiles: {
    './app/store/serviceApi.ts': {
      exportName: 'serviceApi',
      filterEndpoints: (name) => name !== 'getPublicTournamentParticipants',
    },
    './app/store/publicTournamentParticipantsApi.ts': {
      exportName: 'publicTournamentParticipantsApi',
      filterEndpoints: 'getPublicTournamentParticipants',
    },
  },
  hooks: true, // generate react hooks
  tag: true, // generate cache invalidation tags (Swashbuckle creates a tag per controller)
}