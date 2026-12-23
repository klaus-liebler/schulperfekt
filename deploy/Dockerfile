FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /quelle
COPY . .
# Gemeinsame Bausteine kommen als Git-Submodul (extern/coreperfect); ohne „git submodule update --init“ fehlt das Projekt
RUN test -f extern/coreperfect/src/CorePerfect.Oberflaeche/CorePerfect.Oberflaeche.csproj || (echo "Submodul extern/coreperfect fehlt: vor dem Bauen git submodule update --init ausführen" >&2 && exit 1)
RUN dotnet publish src/SchulPerfekt.Web/SchulPerfekt.Web.csproj -c Release -o /ausgabe

FROM mcr.microsoft.com/dotnet/aspnet:11.0
# Folienwandler für Monitor-Präsentationen (PPTX/PDF → Bilder): optional, weil LibreOffice das Abbild um mehrere hundert MB vergrößert.
# Bauen mit:  docker build --build-arg FOLIENWANDLER=1 …   Ohne: Folien als Bilder hochladen (PowerPoint: Exportieren → PNG).
ARG FOLIENWANDLER=0
RUN if [ "$FOLIENWANDLER" = "1" ]; then apt-get update && apt-get install -y --no-install-recommends libreoffice-impress-nogui poppler-utils fonts-dejavu     && rm -rf /var/lib/apt/lists/*; fi
WORKDIR /app
COPY --from=build /ausgabe .
EXPOSE 8080
HEALTHCHECK CMD ["dotnet", "SchulPerfekt.Web.dll", "--gesundheit"]
ENTRYPOINT ["dotnet", "SchulPerfekt.Web.dll"]
