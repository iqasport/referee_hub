const config = require('./openapi-config');

module.exports = {
  ...config,
  outputFile: './app/store/teamPracticesApi.ts',
  exportName: 'teamPracticesApi',
  filterEndpoints: (_, definition) => definition.operation.tags?.some(tag => tag.startsWith('Practice')) === true,
};
