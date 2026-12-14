# DEM

Console Codetex per le anagrafiche DEM. Il browser parla con Next.js, Next.js inoltra `/api` all'API .NET 10, l'API chiama solo procedure Oracle.

Le procedure non sono ancora collegate: i nomi restano vuoti in `src/Dem.Infrastructure.Oracle/ProcedureNames.cs` finché il collega non consegna il contratto. L'API risponde allora con il messaggio del contratto mancante, senza SQL inventato.

## Avvio

API, dalla cartella del repository:

```powershell
dotnet run --project src/Dem.Api --launch-profile http
```

Console, in un altro terminale:

```powershell
npm run dev --prefix src/dem-web
```

La console è su `http://localhost:3000`. L'API è su `http://localhost:5080`. In sviluppo il documento OpenAPI si apre da Scalar su `http://localhost:5080/scalar/v1`.

## Connessione Oracle

Non va nel git. In sviluppo si mette nei user secrets del progetto API:

```powershell
dotnet user-secrets set "Oracle:ConnectionString" "Data Source=HOST:1521/SERVICE;User Id=UTENTE;Password=PASSWORD;" --project src/Dem.Api
```

La forma del valore, con segnaposto, è in `src/Dem.Api/appsettings.Development.example.json`. L'elenco non restituisce password né stringhe di connessione.
