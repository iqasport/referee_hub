module.exports = {
  schemaFile: process.env.SWAGGER_SCHEMA_URL || 'http://localhost:5000/swagger/v1/swagger.json',
  apiFile: './app/store/baseApi.ts',
  apiImport: 'baseApi',
  outputFile: './app/store/serviceApi.ts',
  exportName: 'serviceApi',
  hooks: true, // generate react hooks
  tag: true, // generate cache invalidation tags (Swashbuckle creates a tag per controller)
  filterEndpoints: (_, definition) => !definition.operation.tags?.some(tag => tag.startsWith('Practice')),
}