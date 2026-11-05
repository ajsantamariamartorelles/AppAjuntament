# Manual: donar d'alta un voluntari per a la gestió de gats

Guia ràpida per registrar una persona com a voluntària de les **colònies felines**.

## Abans de començar

- Cal tenir a mà les dades de la persona: nom, cognoms i DNI/NIE (obligatoris), i si es vol, correu i mòbil.
- La persona ha d'haver **signat l'autorització de tractament de dades** per als serveis de l'Ajuntament. Sense això no es pot crear a l'aplicació.

## Pas a pas

1. Al menú, entra a **Voluntaris** i prem el botó per crear un voluntari nou (`/voluntaris/nou`).

2. **Persona.** El voluntari sempre va lligat a una persona del registre de tercers.
   - Escriu el nom, els cognoms o el DNI al cercador i prem la lupa.
   - Si apareix, fes-hi clic per seleccionar-la.
   - Si no hi és, prem **Nova persona**, omple nom, cognoms i DNI/NIE, marca la casella de confirmació de l'autorització de dades i prem **Crear i seleccionar**.

3. **Dades de contacte.** Si cal, indica un *telèfon d'emergència* (alternatiu al de la persona).

4. **Dades del voluntariat.**
   - **Àmbits de voluntariat:** marca **Àmbit ambiental**. En marcar-lo, a sota apareixen els subàmbits.
   - Dins l'àmbit ambiental, marca el subàmbit **Colònies felines** (gestió i cura de colònies de gats). Aquest és el subàmbit que identifica els voluntaris de gats.
   - **Estat:** tria'n un (p. ex. *Candidat* si encara s'ha de validar, o *Actiu* si ja participa).
   - **Ens:** selecciona l'ens al qual pertany.
   - **Coordinador** i **Enllaç amb Ajuntament** (opcionals): només apareixen si hi ha voluntaris que puguin fer aquests papers.

5. **Informació addicional** (opcional): habilitats, disponibilitat i observacions.

6. Prem **Guardar**. Surt un avís de «Voluntari guardat correctament!» i tornes al llistat.

## Fitxa en PDF dels voluntaris de gats

La fitxa del voluntari s'emet amb l'adreça `/api/pdf/volunteer-form/<número de voluntari>`. Només funciona si el voluntari té assignat el subàmbit **Colònies felines**; si no, retorna un error.

> Nota: el codi que hauria d'obrir la fitxa automàticament en guardar busca un *àmbit* anomenat «Colonies felines» (sense accent), però «Colònies felines» és un *subàmbit*. Per això, avui, l'obertura automàtica no s'activa i la fitxa s'ha de demanar a mà. Pendent de corregir.

## Després de l'alta

- Edita el voluntari (des del llistat) per adjuntar la documentació al quadre **Documents** (`VOLUNTARI_ALTA`).
- Quan s'hagi signat l'acord d'incorporació, marca **Acord signat** (només visible en editar).
- Quan deixi de col·laborar, desmarca **Voluntari actiu** i indica la data i el motiu de la baixa.
