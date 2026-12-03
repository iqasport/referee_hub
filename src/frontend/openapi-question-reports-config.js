module.exports = {
  schemaFile: 'http://localhost:5000/swagger/v1/swagger.json',
  apiFile: './app/store/baseApi.ts',
  apiImport: 'baseApi',
  outputFile: './app/store/questionReportsApi.ts',
  exportName: 'questionReportsApi',
  filterEndpoints: ['reportTestQuestion'],
  hooks: true,
  tag: true,
};
