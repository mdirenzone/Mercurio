-- ESEGUITO SU MERCURIO IL 28/12/2026: non rilanciarlo. Tabelle Oracle (schema MERCURIO) per la tab Data flows monitoring.
-- Vedi docs/guida-integrazione-data-flow-monitoring.md, capitolo 10.
--
-- Traduzione delle tabelle SQL Server della console online, con prefisso di colonna e blocco di audit
-- come gli altri script in src/Dem.Infrastructure.Oracle/Data.
--
-- Scelte:
--   * gli ID arrivano dall'origine e non sono identity: la console locale non crea trasmissioni;
--   * datetime diventa TIMESTAMP(3), per non perdere i millesimi;
--   * nessun default sulle date: vale solo il valore copiato dall'origine;
--   * il catalogo online sta in tabelle dedicate MRC_MON*, separate da quelle gia' esistenti;
--   * trigger di audit solo sulle tabelle di decodifica. Sulle altre, a volume alto, leggerebbe v$session
--     a ogni riga: li' le colonne di audit le valorizza chi carica i dati.
--
-- Lo script crea soltanto oggetti nuovi e inserisce una sola riga, in MRC_SINCRONIZZAZIONI.
-- Eseguirlo una volta, connessi come MERCURIO, con SQL*Plus, SQLcl o SQL Developer (F5, "Esegui script").
-- Al primo errore si ferma. In Oracle le CREATE gia' riuscite restano: prima di rilanciarlo vanno eliminate.

SET DEFINE OFF
WHENEVER SQLERROR EXIT SQL.SQLCODE ROLLBACK


-- TB_LOG_EVENT_TYPES
-- Tipi di evento del log: Information, Warning, Error.

CREATE SEQUENCE SEQ_MRC_TIPIEVENTO MINVALUE 1 MAXVALUE 999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER NOCYCLE NOKEEP NOSCALE GLOBAL;

CREATE TABLE MRC_TIPIEVENTO (
    TPEV_DATAINS      DATE,
    TPEV_USERINS      VARCHAR2(60 BYTE),
    TPEV_PCINS        VARCHAR2(60 BYTE),
    TPEV_DATAUPD      DATE,
    TPEV_USERUPD      VARCHAR2(60 BYTE),
    TPEV_PCUPD        VARCHAR2(60 BYTE),
    TPEV_SEQ          NUMBER(12,0),
    TPEV_ID           NUMBER(10,0) NOT NULL,
    TPEV_CODE         NUMBER(10,0) NOT NULL,
    TPEV_DESCRIPTION  VARCHAR2(50 CHAR),
    CONSTRAINT PK_MRC_TIPIEVENTO PRIMARY KEY (TPEV_CODE)
);

COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_TIPIEVENTO.TPEV_SEQ IS 'Sequenza operazione di inserimento o modifica';

CREATE OR REPLACE TRIGGER tr_tpev_timestamp
BEFORE INSERT OR UPDATE
ON MRC_TIPIEVENTO
REFERENCING NEW AS NEW OLD AS OLD
FOR EACH ROW
DECLARE
    os     varchar2(64);
    v_user varchar2(50);
BEGIN
    SELECT osuser INTO os FROM v$session WHERE audsid = USERENV('sessionid');
    os := SUBSTR(os, LENGTH(os) - 5, 6);

    IF INSERTING THEN
        :new.tpev_datains := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
            IF v_user IS NOT NULL THEN
                :new.tpev_userins := v_user;
            END IF;
        END IF;

        SELECT machine INTO :new.tpev_pcins FROM v$session WHERE audsid = USERENV('sessionid');

        :new.tpev_dataupd := :new.tpev_datains;
        :new.tpev_userupd := :new.tpev_userins;
        :new.tpev_pcupd   := :new.tpev_pcins;
    ELSE
        :new.tpev_datains := :old.tpev_datains;
        :new.tpev_userins := :old.tpev_userins;
        :new.tpev_pcins   := :old.tpev_pcins;

        :new.tpev_dataupd := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
        END IF;

        IF v_user IS NOT NULL THEN
            :new.tpev_userupd := v_user;
        END IF;

        SELECT machine INTO :new.tpev_pcupd FROM v$session WHERE audsid = USERENV('sessionid');
    END IF;

    SELECT seq_mrc_tipievento.NEXTVAL INTO :new.tpev_seq FROM dual;
END;
/

-- TB_LOG_EVENT_SOURCES
-- Origine degli eventi: console web, RX Gateway, RX Core, TX Core, TX Sender.

CREATE SEQUENCE SEQ_MRC_SORGENTIEVENTO MINVALUE 1 MAXVALUE 999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER NOCYCLE NOKEEP NOSCALE GLOBAL;

CREATE TABLE MRC_SORGENTIEVENTO (
    SREV_DATAINS      DATE,
    SREV_USERINS      VARCHAR2(60 BYTE),
    SREV_PCINS        VARCHAR2(60 BYTE),
    SREV_DATAUPD      DATE,
    SREV_USERUPD      VARCHAR2(60 BYTE),
    SREV_PCUPD        VARCHAR2(60 BYTE),
    SREV_SEQ          NUMBER(12,0),
    SREV_ID           NUMBER(10,0) NOT NULL,
    SREV_CODE         NUMBER(10,0) NOT NULL,
    SREV_DESCRIPTION  VARCHAR2(50 CHAR),
    CONSTRAINT PK_MRC_SORGENTIEVENTO PRIMARY KEY (SREV_CODE)
);

COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_SORGENTIEVENTO.SREV_SEQ IS 'Sequenza operazione di inserimento o modifica';

CREATE OR REPLACE TRIGGER tr_srev_timestamp
BEFORE INSERT OR UPDATE
ON MRC_SORGENTIEVENTO
REFERENCING NEW AS NEW OLD AS OLD
FOR EACH ROW
DECLARE
    os     varchar2(64);
    v_user varchar2(50);
BEGIN
    SELECT osuser INTO os FROM v$session WHERE audsid = USERENV('sessionid');
    os := SUBSTR(os, LENGTH(os) - 5, 6);

    IF INSERTING THEN
        :new.srev_datains := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
            IF v_user IS NOT NULL THEN
                :new.srev_userins := v_user;
            END IF;
        END IF;

        SELECT machine INTO :new.srev_pcins FROM v$session WHERE audsid = USERENV('sessionid');

        :new.srev_dataupd := :new.srev_datains;
        :new.srev_userupd := :new.srev_userins;
        :new.srev_pcupd   := :new.srev_pcins;
    ELSE
        :new.srev_datains := :old.srev_datains;
        :new.srev_userins := :old.srev_userins;
        :new.srev_pcins   := :old.srev_pcins;

        :new.srev_dataupd := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
        END IF;

        IF v_user IS NOT NULL THEN
            :new.srev_userupd := v_user;
        END IF;

        SELECT machine INTO :new.srev_pcupd FROM v$session WHERE audsid = USERENV('sessionid');
    END IF;

    SELECT seq_mrc_sorgentievento.NEXTVAL INTO :new.srev_seq FROM dual;
END;
/

-- TB_LOG_ERROR_CODES
-- Descrizioni dei codici errore del log.

CREATE SEQUENCE SEQ_MRC_CODICIERRORE MINVALUE 1 MAXVALUE 999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER NOCYCLE NOKEEP NOSCALE GLOBAL;

CREATE TABLE MRC_CODICIERRORE (
    CDER_DATAINS      DATE,
    CDER_USERINS      VARCHAR2(60 BYTE),
    CDER_PCINS        VARCHAR2(60 BYTE),
    CDER_DATAUPD      DATE,
    CDER_USERUPD      VARCHAR2(60 BYTE),
    CDER_PCUPD        VARCHAR2(60 BYTE),
    CDER_SEQ          NUMBER(12,0),
    CDER_ID           NUMBER(10,0) NOT NULL,
    CDER_CODE         NUMBER(10,0) NOT NULL,
    CDER_DESCRIPTION  VARCHAR2(500 CHAR),
    CONSTRAINT PK_MRC_CODICIERRORE PRIMARY KEY (CDER_CODE)
);

COMMENT ON COLUMN MRC_CODICIERRORE.CDER_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_CODICIERRORE.CDER_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_CODICIERRORE.CDER_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_CODICIERRORE.CDER_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_CODICIERRORE.CDER_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_CODICIERRORE.CDER_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_CODICIERRORE.CDER_SEQ IS 'Sequenza operazione di inserimento o modifica';

CREATE OR REPLACE TRIGGER tr_cder_timestamp
BEFORE INSERT OR UPDATE
ON MRC_CODICIERRORE
REFERENCING NEW AS NEW OLD AS OLD
FOR EACH ROW
DECLARE
    os     varchar2(64);
    v_user varchar2(50);
BEGIN
    SELECT osuser INTO os FROM v$session WHERE audsid = USERENV('sessionid');
    os := SUBSTR(os, LENGTH(os) - 5, 6);

    IF INSERTING THEN
        :new.cder_datains := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
            IF v_user IS NOT NULL THEN
                :new.cder_userins := v_user;
            END IF;
        END IF;

        SELECT machine INTO :new.cder_pcins FROM v$session WHERE audsid = USERENV('sessionid');

        :new.cder_dataupd := :new.cder_datains;
        :new.cder_userupd := :new.cder_userins;
        :new.cder_pcupd   := :new.cder_pcins;
    ELSE
        :new.cder_datains := :old.cder_datains;
        :new.cder_userins := :old.cder_userins;
        :new.cder_pcins   := :old.cder_pcins;

        :new.cder_dataupd := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
        END IF;

        IF v_user IS NOT NULL THEN
            :new.cder_userupd := v_user;
        END IF;

        SELECT machine INTO :new.cder_pcupd FROM v$session WHERE audsid = USERENV('sessionid');
    END IF;

    SELECT seq_mrc_codicierrore.NEXTVAL INTO :new.cder_seq FROM dual;
END;
/

-- TB_AN_TRANSMISSION_STATUS_CODES
-- Codici di avanzamento. TRS_STATUS (90, 190, 390...) corrisponde a CDST_STATUS_CODE, non a CDST_ID.

CREATE SEQUENCE SEQ_MRC_CODICISTATOTRASMISSIONE MINVALUE 1 MAXVALUE 999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER NOCYCLE NOKEEP NOSCALE GLOBAL;

CREATE TABLE MRC_CODICISTATOTRASMISSIONE (
    CDST_DATAINS                DATE,
    CDST_USERINS                VARCHAR2(60 BYTE),
    CDST_PCINS                  VARCHAR2(60 BYTE),
    CDST_DATAUPD                DATE,
    CDST_USERUPD                VARCHAR2(60 BYTE),
    CDST_PCUPD                  VARCHAR2(60 BYTE),
    CDST_SEQ                    NUMBER(12,0),
    CDST_ID                     NUMBER(10,0) NOT NULL,
    CDST_STATUS_CODE            VARCHAR2(50 CHAR) NOT NULL,
    CDST_RETRIES                NUMBER(10,0),
    CDST_TEST                   NUMBER(1,0),
    CDST_DESCRIPTION            VARCHAR2(255 CHAR) NOT NULL,
    CDST_TYPE                   VARCHAR2(2 CHAR),
    CDST_WEB_DESCRIPTION        VARCHAR2(255 CHAR),
    CDST_NOTE                   VARCHAR2(255 CHAR),
    CDST_NOTIFY_TYPE            NUMBER(10,0),
    CDST_NOTIFY_DESTINATION     VARCHAR2(255 CHAR),
    CDST_NOTIFY_SUBJECT         VARCHAR2(255 CHAR),
    CDST_NOTIFY_RETRY_INTERVAL  NUMBER(10,0),
    CONSTRAINT PK_MRC_CODICISTATOTRASMISSIONE PRIMARY KEY (CDST_ID)
);

COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_CODICISTATOTRASMISSIONE.CDST_SEQ IS 'Sequenza operazione di inserimento o modifica';

CREATE OR REPLACE TRIGGER tr_cdst_timestamp
BEFORE INSERT OR UPDATE
ON MRC_CODICISTATOTRASMISSIONE
REFERENCING NEW AS NEW OLD AS OLD
FOR EACH ROW
DECLARE
    os     varchar2(64);
    v_user varchar2(50);
BEGIN
    SELECT osuser INTO os FROM v$session WHERE audsid = USERENV('sessionid');
    os := SUBSTR(os, LENGTH(os) - 5, 6);

    IF INSERTING THEN
        :new.cdst_datains := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
            IF v_user IS NOT NULL THEN
                :new.cdst_userins := v_user;
            END IF;
        END IF;

        SELECT machine INTO :new.cdst_pcins FROM v$session WHERE audsid = USERENV('sessionid');

        :new.cdst_dataupd := :new.cdst_datains;
        :new.cdst_userupd := :new.cdst_userins;
        :new.cdst_pcupd   := :new.cdst_pcins;
    ELSE
        :new.cdst_datains := :old.cdst_datains;
        :new.cdst_userins := :old.cdst_userins;
        :new.cdst_pcins   := :old.cdst_pcins;

        :new.cdst_dataupd := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
        END IF;

        IF v_user IS NOT NULL THEN
            :new.cdst_userupd := v_user;
        END IF;

        SELECT machine INTO :new.cdst_pcupd FROM v$session WHERE audsid = USERENV('sessionid');
    END IF;

    SELECT seq_mrc_codicistatotrasmissione.NEXTVAL INTO :new.cdst_seq FROM dual;
END;
/

-- CATALOGO DEDICATO AL MONITORAGGIO (MRC_MON*)
-- Copia di sola lettura del catalogo online, con gli stessi ID. La tab usa solo queste tabelle.
-- Non sostituisce MRC_FLUSSI, MRC_ATTORI, ecc.: li' alcuni ID appartengono a righe diverse da quelle online.
-- Non modificarle a mano: ogni copia le riallinea all'origine.

-- TB_AN_COMPANIES

CREATE TABLE MRC_MONCOMPAGNIE (
    MCMP_DATAINS      DATE,
    MCMP_USERINS      VARCHAR2(60 BYTE),
    MCMP_PCINS        VARCHAR2(60 BYTE),
    MCMP_DATAUPD      DATE,
    MCMP_USERUPD      VARCHAR2(60 BYTE),
    MCMP_PCUPD        VARCHAR2(60 BYTE),
    MCMP_SEQ          NUMBER(12,0),
    MCMP_ID           NUMBER(10,0) NOT NULL,
    MCMP_CODE         VARCHAR2(50 CHAR) NOT NULL,
    MCMP_DESCRIPTION  VARCHAR2(50 CHAR) NOT NULL,
    MCMP_ACTIVE       NUMBER(1,0),
    MCMP_DELETED      NUMBER(1,0),
    CONSTRAINT PK_MRC_MONCOMPAGNIE PRIMARY KEY (MCMP_ID)
);

COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_MONCOMPAGNIE.MCMP_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_AN_PLANTS

CREATE TABLE MRC_MONSTABILIMENTI (
    MSTB_DATAINS      DATE,
    MSTB_USERINS      VARCHAR2(60 BYTE),
    MSTB_PCINS        VARCHAR2(60 BYTE),
    MSTB_DATAUPD      DATE,
    MSTB_USERUPD      VARCHAR2(60 BYTE),
    MSTB_PCUPD        VARCHAR2(60 BYTE),
    MSTB_SEQ          NUMBER(12,0),
    MSTB_ID           NUMBER(10,0) NOT NULL,
    MSTB_CODE         VARCHAR2(50 CHAR) NOT NULL,
    MSTB_DESCRIPTION  VARCHAR2(255 CHAR) NOT NULL,
    MSTB_ID_COMPANY   NUMBER(10,0),
    MSTB_ACTIVE       NUMBER(1,0),
    MSTB_DELETED      NUMBER(1,0),
    CONSTRAINT PK_MRC_MONSTABILIMENTI PRIMARY KEY (MSTB_ID),
    CONSTRAINT FK_MRC_MONSTABILIMENTI_COMPAGNIE
        FOREIGN KEY (MSTB_ID_COMPANY) REFERENCES MRC_MONCOMPAGNIE (MCMP_ID)
);

COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_MONSTABILIMENTI.MSTB_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_AN_ACTORS

CREATE TABLE MRC_MONATTORI (
    MATT_DATAINS      DATE,
    MATT_USERINS      VARCHAR2(60 BYTE),
    MATT_PCINS        VARCHAR2(60 BYTE),
    MATT_DATAUPD      DATE,
    MATT_USERUPD      VARCHAR2(60 BYTE),
    MATT_PCUPD        VARCHAR2(60 BYTE),
    MATT_SEQ          NUMBER(12,0),
    MATT_ID           NUMBER(10,0) NOT NULL,
    MATT_ACTGUID      RAW(16) NOT NULL,
    MATT_CODE         VARCHAR2(10 CHAR) NOT NULL,
    MATT_ID_COMPANY   NUMBER(10,0),
    MATT_DESCRIPTION  VARCHAR2(255 CHAR) NOT NULL,
    MATT_ACTIVE       NUMBER(1,0),
    MATT_DELETED      NUMBER(1,0),
    CONSTRAINT PK_MRC_MONATTORI PRIMARY KEY (MATT_ID),
    CONSTRAINT FK_MRC_MONATTORI_COMPAGNIE
        FOREIGN KEY (MATT_ID_COMPANY) REFERENCES MRC_MONCOMPAGNIE (MCMP_ID)
);

COMMENT ON COLUMN MRC_MONATTORI.MATT_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_MONATTORI.MATT_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_MONATTORI.MATT_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_MONATTORI.MATT_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_MONATTORI.MATT_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_MONATTORI.MATT_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_MONATTORI.MATT_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_AN_DOC_TYPES

CREATE TABLE MRC_MONTIPIDOCUMENTO (
    MTDO_DATAINS      DATE,
    MTDO_USERINS      VARCHAR2(60 BYTE),
    MTDO_PCINS        VARCHAR2(60 BYTE),
    MTDO_DATAUPD      DATE,
    MTDO_USERUPD      VARCHAR2(60 BYTE),
    MTDO_PCUPD        VARCHAR2(60 BYTE),
    MTDO_SEQ          NUMBER(12,0),
    MTDO_ID           NUMBER(10,0) NOT NULL,
    MTDO_CODE         VARCHAR2(50 CHAR) NOT NULL,
    MTDO_DESCRIPTION  VARCHAR2(255 CHAR) NOT NULL,
    MTDO_ACTIVE       NUMBER(1,0),
    MTDO_DELETED      NUMBER(1,0),
    CONSTRAINT PK_MRC_MONTIPIDOCUMENTO PRIMARY KEY (MTDO_ID)
);

COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_MONTIPIDOCUMENTO.MTDO_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_AN_FLOWS

CREATE TABLE MRC_MONFLUSSI (
    MFLU_DATAINS           DATE,
    MFLU_USERINS           VARCHAR2(60 BYTE),
    MFLU_PCINS             VARCHAR2(60 BYTE),
    MFLU_DATAUPD           DATE,
    MFLU_USERUPD           VARCHAR2(60 BYTE),
    MFLU_PCUPD             VARCHAR2(60 BYTE),
    MFLU_SEQ               NUMBER(12,0),
    MFLU_ID                NUMBER(10,0) NOT NULL,
    MFLU_GUID              RAW(16),
    MFLU_DESCRIPTION       VARCHAR2(500 CHAR),
    MFLU_ID_COMPANY        NUMBER(10,0) NOT NULL,
    MFLU_ID_PLANT          NUMBER(10,0) NOT NULL,
    MFLU_ID_ACTOR          NUMBER(10,0) NOT NULL,
    MFLU_ID_DOC_TYPE       NUMBER(10,0) NOT NULL,
    MFLU_ID_DELIVERY_TYPE  NUMBER(10,0) NOT NULL,
    MFLU_IS_TX_MANUAL      NUMBER(1,0) DEFAULT 0 NOT NULL,
    MFLU_ACTIVE            NUMBER(1,0),
    MFLU_DELETED           NUMBER(1,0) NOT NULL,
    CONSTRAINT PK_MRC_MONFLUSSI PRIMARY KEY (MFLU_ID),
    CONSTRAINT FK_MRC_MONFLUSSI_COMPAGNIE
        FOREIGN KEY (MFLU_ID_COMPANY) REFERENCES MRC_MONCOMPAGNIE (MCMP_ID),
    CONSTRAINT FK_MRC_MONFLUSSI_STABILIMENTI
        FOREIGN KEY (MFLU_ID_PLANT) REFERENCES MRC_MONSTABILIMENTI (MSTB_ID),
    CONSTRAINT FK_MRC_MONFLUSSI_ATTORI
        FOREIGN KEY (MFLU_ID_ACTOR) REFERENCES MRC_MONATTORI (MATT_ID),
    CONSTRAINT FK_MRC_MONFLUSSI_TIPIDOCUMENTO
        FOREIGN KEY (MFLU_ID_DOC_TYPE) REFERENCES MRC_MONTIPIDOCUMENTO (MTDO_ID)
);

CREATE INDEX NDX_MRC_MONFLUSSI_PERIMETRO ON MRC_MONFLUSSI (MFLU_ID_COMPANY, MFLU_ID_PLANT, MFLU_ID_ACTOR, MFLU_ID_DOC_TYPE);

COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_MONFLUSSI.MFLU_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_AN_FLOWS_DATA

CREATE TABLE MRC_MONDATIFLUSSO (
    MDFL_DATAINS      DATE,
    MDFL_USERINS      VARCHAR2(60 BYTE),
    MDFL_PCINS        VARCHAR2(60 BYTE),
    MDFL_DATAUPD      DATE,
    MDFL_USERUPD      VARCHAR2(60 BYTE),
    MDFL_PCUPD        VARCHAR2(60 BYTE),
    MDFL_SEQ          NUMBER(12,0),
    MDFL_ID           NUMBER(10,0) NOT NULL,
    MDFL_ID_FLOW      NUMBER(10,0),
    MDFL_PROGR        NUMBER(10,0),
    MDFL_DESCRIPTION  VARCHAR2(255 CHAR),
    MDFL_ACTIVE       NUMBER(1,0),
    MDFL_DELETED      NUMBER(1,0),
    CONSTRAINT PK_MRC_MONDATIFLUSSO PRIMARY KEY (MDFL_ID),
    CONSTRAINT FK_MRC_MONDATIFLUSSO_FLUSSI
        FOREIGN KEY (MDFL_ID_FLOW) REFERENCES MRC_MONFLUSSI (MFLU_ID)
);

CREATE INDEX NDX_MRC_MONDATIFLUSSO_IDFLOW ON MRC_MONDATIFLUSSO (MDFL_ID_FLOW);

COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_MONDATIFLUSSO.MDFL_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_TRANSMISSIONS
-- Una riga per trasmissione. Lo stabilimento della riga puo' differire da quello del flusso: la tab usa
-- quello del flusso. Nessuna foreign key verso flusso, stabilimento e attore, come in origine:
-- esistono trasmissioni con ID_FLOW = -1 o senza attore.

CREATE TABLE MRC_TRASMISSIONI (
    TRS_DATAINS           DATE,
    TRS_USERINS           VARCHAR2(60 BYTE),
    TRS_PCINS             VARCHAR2(60 BYTE),
    TRS_DATAUPD           DATE,
    TRS_USERUPD           VARCHAR2(60 BYTE),
    TRS_PCUPD             VARCHAR2(60 BYTE),
    TRS_SEQ               NUMBER(12,0),
    TRS_ID                NUMBER(19,0) NOT NULL,
    TRS_ID_DELIVERY_TYPE  NUMBER(10,0),
    TRS_ID_FLOW           NUMBER(10,0),
    TRS_DATE_RECEPTION    TIMESTAMP(3),
    TRS_DATE_PROCESS      TIMESTAMP(3),
    TRS_DATE_SEND         TIMESTAMP(3),
    TRS_ID_PLANT          NUMBER(10,0),
    TRS_ID_TRANS_HOST     NUMBER(19,0),
    TRS_DOC_KEY           VARCHAR2(20 CHAR),
    TRS_STATUS            NUMBER(10,0) NOT NULL,
    TRS_ERROR_TYPE_DEM    NUMBER(10,0) DEFAULT 0 NOT NULL,
    TRS_ERROR_TYPE_HOST   VARCHAR2(200 CHAR) DEFAULT '0',
    TRS_EVENT_TYPE        NUMBER(10,0),
    TRS_EVENT_ID_KEY      NUMBER(10,0),
    TRS_IS_TEST           NUMBER(10,0) DEFAULT 0 NOT NULL,
    TRS_TEST_STEP         NUMBER(10,0),
    TRS_IS_RETRY          NUMBER(10,0) DEFAULT 0,
    TRS_RETRIES_DONE      NUMBER(10,0),
    TRS_IS_SCHEDULED      NUMBER(10,0) NOT NULL,
    TRS_ID_MAILMESSAGE    VARCHAR2(100 CHAR),
    TRS_DOC_INFO_MASTER   VARCHAR2(500 CHAR),
    TRS_ID_ACTOR          NUMBER(10,0),
    CONSTRAINT PK_MRC_TRASMISSIONI PRIMARY KEY (TRS_ID)
);

CREATE INDEX NDX_MRC_TRASMISSIONI_DATERECEPTION ON MRC_TRASMISSIONI (TRS_DATE_RECEPTION);
CREATE INDEX NDX_MRC_TRASMISSIONI_PLANTACTOR ON MRC_TRASMISSIONI (TRS_ID_PLANT, TRS_ID_ACTOR, TRS_DATE_RECEPTION);
CREATE INDEX NDX_MRC_TRASMISSIONI_IDFLOW ON MRC_TRASMISSIONI (TRS_ID_FLOW);

COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_TRASMISSIONI.TRS_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_TRANSMISSIONS_DATA
-- File di una trasmissione. Le credenziali del canale (SOURCE_USERNAME, SOURCE_PASSWORD, SSHKEY)
-- sono escluse di proposito: la tab non le usa.

CREATE TABLE MRC_DATITRASMISSIONE (
    DTRS_DATAINS           DATE,
    DTRS_USERINS           VARCHAR2(60 BYTE),
    DTRS_PCINS             VARCHAR2(60 BYTE),
    DTRS_DATAUPD           DATE,
    DTRS_USERUPD           VARCHAR2(60 BYTE),
    DTRS_PCUPD             VARCHAR2(60 BYTE),
    DTRS_SEQ               NUMBER(12,0),
    DTRS_ID                NUMBER(19,0) NOT NULL,
    DTRS_ID_TRANS          NUMBER(19,0),
    DTRS_ID_FLOW_DATA      NUMBER(10,0),
    DTRS_ID_TRANSFER_TYPE  NUMBER(10,0),
    DTRS_SOURCE_NAME       VARCHAR2(50 CHAR),
    DTRS_SOURCE_PATH       VARCHAR2(256 CHAR),
    DTRS_FILE_ROOT         VARCHAR2(256 CHAR),
    DTRS_FILE_PATH         VARCHAR2(256 CHAR),
    DTRS_FILE_NAME_LOCAL   VARCHAR2(256 CHAR),
    DTRS_FILE_NAME         VARCHAR2(256 CHAR),
    DTRS_FILE_SIZE         NUMBER(10,0) DEFAULT 0 NOT NULL,
    DTRS_MD5               VARCHAR2(100 CHAR),
    DTRS_MAIL_TO           VARCHAR2(950 CHAR),
    DTRS_MAIL_CCN          VARCHAR2(100 CHAR),
    DTRS_MAIL_BCN          VARCHAR2(100 CHAR),
    DTRS_MAIL_SUBJECT      VARCHAR2(256 CHAR),
    DTRS_MAIL_BODY         VARCHAR2(500 CHAR),
    DTRS_LAST_UPD          TIMESTAMP(3),
    CONSTRAINT PK_MRC_DATITRASMISSIONE PRIMARY KEY (DTRS_ID),
    CONSTRAINT FK_MRC_DATITRASMISSIONE_TRASMISSIONI
        FOREIGN KEY (DTRS_ID_TRANS) REFERENCES MRC_TRASMISSIONI (TRS_ID)
);

CREATE INDEX NDX_MRC_DATITRASMISSIONE_IDTRANS ON MRC_DATITRASMISSIONE (DTRS_ID_TRANS);

COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_DATITRASMISSIONE.DTRS_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_LOG_EVENTS
-- Eventi di una trasmissione. LGEV_ID_REF = TRS_ID, senza foreign key come in origine.

CREATE TABLE MRC_LOGEVENTI (
    LGEV_DATAINS              DATE,
    LGEV_USERINS              VARCHAR2(60 BYTE),
    LGEV_PCINS                VARCHAR2(60 BYTE),
    LGEV_DATAUPD              DATE,
    LGEV_USERUPD              VARCHAR2(60 BYTE),
    LGEV_PCUPD                VARCHAR2(60 BYTE),
    LGEV_SEQ                  NUMBER(12,0),
    LGEV_ID                   NUMBER(19,0) NOT NULL,
    LGEV_ID_REF               NUMBER(19,0) NOT NULL,
    LGEV_EVENT_TYPE           NUMBER(10,0) NOT NULL,
    LGEV_EVENT_SOURCE         NUMBER(10,0),
    LGEV_EVENT_SOURCE_DETAIL  VARCHAR2(2000 CHAR),
    LGEV_EVENT_DESCRIPTION    VARCHAR2(2000 CHAR),
    LGEV_EVENT_DATA           CLOB,
    LGEV_EVENT_RESULT_CODE    NUMBER(10,0),
    LGEV_EVENT_DATE           TIMESTAMP(3),
    LGEV_ERROR_CODE           NUMBER(10,0),
    LGEV_ID_USER              NUMBER(10,0) DEFAULT 0 NOT NULL,
    CONSTRAINT PK_MRC_LOGEVENTI PRIMARY KEY (LGEV_ID),
    CONSTRAINT FK_MRC_LOGEVENTI_TIPIEVENTO
        FOREIGN KEY (LGEV_EVENT_TYPE) REFERENCES MRC_TIPIEVENTO (TPEV_CODE),
    CONSTRAINT FK_MRC_LOGEVENTI_SORGENTIEVENTO
        FOREIGN KEY (LGEV_EVENT_SOURCE) REFERENCES MRC_SORGENTIEVENTO (SREV_CODE),
    CONSTRAINT FK_MRC_LOGEVENTI_CODICIERRORE
        FOREIGN KEY (LGEV_ERROR_CODE) REFERENCES MRC_CODICIERRORE (CDER_CODE)
);

CREATE INDEX NDX_MRC_LOGEVENTI_IDREF ON MRC_LOGEVENTI (LGEV_ID_REF, LGEV_ID);

COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_LOGEVENTI.LGEV_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- TB_HOST_DEM_RXFILE
-- Righe RX inviate all'host nella giornata: SCHO_STATUS 30 = accettata, -10 = scartata.
-- Gli scarti determinano ErrGiallo e KO sulle RX completate. Online la tabella viene svuotata:
-- la copia deve riportare anche le cancellazioni.

CREATE TABLE MRC_SCARTIHOST (
    SCHO_DATAINS   DATE,
    SCHO_USERINS   VARCHAR2(60 BYTE),
    SCHO_PCINS     VARCHAR2(60 BYTE),
    SCHO_DATAUPD   DATE,
    SCHO_USERUPD   VARCHAR2(60 BYTE),
    SCHO_PCUPD     VARCHAR2(60 BYTE),
    SCHO_SEQ       NUMBER(12,0),
    SCHO_IDROW     NUMBER(19,0) NOT NULL,
    SCHO_IDTRANS   NUMBER(19,0) NOT NULL,
    SCHO_IDFLOW    NUMBER(10,0) NOT NULL,
    SCHO_DATEINS   DATE,
    SCHO_TEXTFLD   VARCHAR2(4000 BYTE),
    SCHO_TEXTFLD1  VARCHAR2(4000 BYTE),
    SCHO_TEXTFLD2  VARCHAR2(4000 BYTE),
    SCHO_STATUS    NUMBER(10,0),
    SCHO_LOG       VARCHAR2(256 CHAR),
    CONSTRAINT PK_MRC_SCARTIHOST PRIMARY KEY (SCHO_IDROW)
);

CREATE INDEX NDX_MRC_SCARTIHOST_IDTRANS ON MRC_SCARTIHOST (SCHO_IDTRANS);

COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_SCARTIHOST.SCHO_SEQ IS 'Sequenza operazione di inserimento o modifica';

-- Nessuna origine: stato della copia dal SQL Server
-- Una riga per copia. La riga fa anche da blocco (SELECT ... FOR UPDATE NOWAIT) contro due esecuzioni insieme.

CREATE TABLE MRC_SINCRONIZZAZIONI (
    SINC_DATAINS          DATE,
    SINC_USERINS          VARCHAR2(60 BYTE),
    SINC_PCINS            VARCHAR2(60 BYTE),
    SINC_DATAUPD          DATE,
    SINC_USERUPD          VARCHAR2(60 BYTE),
    SINC_PCUPD            VARCHAR2(60 BYTE),
    SINC_SEQ              NUMBER(12,0),
    SINC_ID               NUMBER(10,0) NOT NULL,
    SINC_NAME             VARCHAR2(50 CHAR) NOT NULL,
    SINC_LAST_START       TIMESTAMP(3),
    SINC_LAST_OK          TIMESTAMP(3),
    SINC_LAST_ERROR_DATE  TIMESTAMP(3),
    SINC_LAST_ERROR       VARCHAR2(2000 CHAR),
    CONSTRAINT PK_MRC_SINCRONIZZAZIONI PRIMARY KEY (SINC_ID),
    CONSTRAINT UK_MRC_SINCRONIZZAZIONI_NAME UNIQUE (SINC_NAME)
);

COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_SINCRONIZZAZIONI.SINC_SEQ IS 'Sequenza operazione di inserimento o modifica';

INSERT INTO MRC_SINCRONIZZAZIONI (SINC_DATAINS, SINC_ID, SINC_NAME) VALUES (SYSDATE, 1, 'MONITORAGGIO');

COMMIT;

-- Controllo finale: 15 tabelle e 4 trigger, tutti VALID.
SELECT object_type, object_name, status
FROM user_objects
WHERE (object_type = 'TABLE' AND (object_name LIKE 'MRC\_MON%' ESCAPE '\'
       OR object_name IN ('MRC_TIPIEVENTO', 'MRC_SORGENTIEVENTO', 'MRC_CODICIERRORE', 'MRC_CODICISTATOTRASMISSIONE',
                          'MRC_TRASMISSIONI', 'MRC_DATITRASMISSIONE', 'MRC_LOGEVENTI', 'MRC_SCARTIHOST', 'MRC_SINCRONIZZAZIONI')))
   OR (object_type = 'TRIGGER' AND object_name IN ('TR_TPEV_TIMESTAMP', 'TR_SREV_TIMESTAMP', 'TR_CDER_TIMESTAMP', 'TR_CDST_TIMESTAMP'))
ORDER BY object_type, object_name;
