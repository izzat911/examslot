FROM node:22-alpine AS ui
WORKDIR /ui
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY EXAMSLOT1.0.csproj ./
RUN dotnet restore EXAMSLOT1.0.csproj
COPY Program.cs Portal.cs Office.cs LocalDatabase.cs Booking.cs Accounts.cs schema.sql appsettings.json ./
RUN dotnet publish EXAMSLOT1.0.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
COPY --from=ui /ui/dist ./wwwroot
EXPOSE 8080
ENTRYPOINT ["dotnet","EXAMSLOT1.0.dll"]
