FROM node:20-alpine AS css-build
WORKDIR /src
COPY package*.json ./
RUN npm ci
COPY Styles/ Styles/
COPY Components/ Components/
COPY tailwind.config.js ./
COPY wwwroot/ wwwroot/
RUN npm run build:css

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS publish
WORKDIR /src
COPY BulkUp.csproj ./
RUN dotnet restore
COPY . ./
COPY --from=css-build /src/wwwroot/tailwind.css ./wwwroot/tailwind.css
RUN dotnet publish -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=publish /app/publish ./
USER $APP_UID
ENTRYPOINT ["dotnet", "BulkUp.dll"]
