# Manual: gestió de voluntaris (alta d'un voluntari de colònies felines)

Guia ràpida per registrar una persona com a voluntària de les **colònies felines**, treballar-hi els documents i posar-la en actiu.

## En resum

1. Es dona d'alta com a **Candidat**: no cal cap signatura.
2. Es descarreguen, s'imprimeixen i es fan signar els documents, que ja porten les dades de la persona.
3. Els papers signats es pugen a la fitxa del voluntari.
4. Quan tot és signat, es posa en estat **Actiu**.

## Abans de començar

- Cal tenir a mà les dades de la persona: nom, cognoms i DNI/NIE (obligatoris), i si es vol, correu, mòbil i adreça. Les dades que falten es poden deixar en blanc als documents i omplir-les a mà.
- La persona ha de signar l'**autorització de tractament de dades** per als serveis de l'Ajuntament. **No cal tenir-la per crear el voluntari**, però sí per posar-lo en estat *Actiu*: abans s'han de pujar els documents signats.

## Pas a pas

1. Al menú, entra a **Voluntaris** i prem el botó per crear un voluntari nou (`/voluntaris/nou`).

2. **Persona.** El voluntari sempre va lligat a una persona del registre de tercers.
   - Escriu el nom, els cognoms o el DNI al cercador i prem la lupa. Si apareix, fes-hi clic per seleccionar-la.
   - Si no hi és, prem **Nova persona**, omple nom, cognoms i DNI/NIE i prem **Crear i seleccionar**. L'autorització de dades no es marca aquí: es confirma més endavant, quan hi hagi els documents pujats.
   - Abans de crear-la, cerca-la pel DNI: si ja és al registre (per exemple perquè fa un curs), selecciona-la i no la dupliquis.

3. **Dades de contacte.** Si cal, indica un *telèfon d'emergència* (alternatiu al de la persona).

4. **Dades del voluntariat.**
   - **Àmbits de voluntariat:** marca **Àmbit ambiental**. En marcar-lo, a sota apareixen els subàmbits.
   - Dins l'àmbit ambiental, marca el subàmbit **Colònies felines** (gestió i cura de colònies de gats). Aquest és el subàmbit que identifica els voluntaris de gats.
   - **Estat:** tria *Candidat* mentre no tingui la documentació signada, i *Actiu* quan ja participi.
   - **Ens:** selecciona l'ens al qual pertany.
   - **Coordinador** i **Enllaç amb Ajuntament** (opcionals): només apareixen si hi ha voluntaris que puguin fer aquests papers.

5. **Informació addicional** (opcional): habilitats, disponibilitat i observacions. La disponibilitat s'escriu després a l'acord d'incorporació.

6. Prem **Guardar**. Surt un avís de «Voluntari guardat correctament!» i et quedes a la fitxa del voluntari, on fas la resta de passos.

7. **Imprimeix els documents.** A la dreta, al quadre **Documents amb les dades**, hi ha els botons que obren en una pestanya nova el PDF amb les dades de la persona ja escrites:
   - **Acord d'incorporació**: per a qualsevol voluntari. Porta nom, DNI, data de naixement, telèfon, correu, adreça, àmbit, activitat i disponibilitat.
   - **Sol·licitud de persona cuidadora (colònies felines)**: l'Annex III, només per als voluntaris amb el subàmbit *Colònies felines*. La província no la tenim registrada: s'omple a mà.

   Recorda desar els canvis abans d'obrir-los, perquè agafen les dades guardades. La data i les signatures s'omplen a mà. Els mateixos botons són a les icones de la fila del voluntari al llistat.

8. **Puja els documents signats.** Al quadre **Documents**, també a la dreta:
   - Tria el **tipus de document**: *Acord de voluntariat* (obligatori, marcat amb asterisc), *Acord colònies felines* (la sol·licitud de persona cuidadora signada; és obligatori als voluntaris de colònies felines) o *Altra documentació*.
   - Tria el fitxer (PDF, imatge, Word o Excel, de fins a 20 MB) i prem **Pujar**.
   - Mentre falti algun document obligatori, el quadre diu «Documents obligatoris pendents» i **res no es pot donar per rebut**: les caselles de l'autorització i d'«Acord signat» queden bloquejades i desmarcades.
   - Cada document es pot **baixar** o **eliminar**.

9. **Posa'l en actiu.**
   - Quan tots els documents obligatoris són pujats, a l'apartat **Persona** es pot marcar que ha signat l'autorització de tractament de dades. Si ja ho estava, hi surt amb la data.
   - Canvia l'**Estat** a *Actiu* i prem **Guardar**.
   - Si falta algun document o la confirmació de l'autorització, l'aplicació no et deixa passar-lo a *Actiu* i t'ho explica; pots deixar-lo com a *Candidat* fins que ho tinguis tot.
   - Un voluntari que ja és *Actiu* no ha de tornar a confirmar res en editar-lo.

## Després de l'alta

- Quan s'hagi signat l'acord d'incorporació, marca **Acord signat** (només visible en editar).
- Quan deixi de col·laborar, desmarca **Voluntari actiu** i indica la data i el motiu de la baixa.

## On es guarden els documents

Els documents pujats es desen al servidor de l'Ajuntament, en una carpeta per voluntari (`voluntaris/<número>`). Només s'hi accedeix des de l'aplicació, amb sessió iniciada: no tenen cap adreça pública.
