-- Parametri globali della console (scheda Configuration).
-- Il catalogo delle chiavi lo inserisce la prima lettura, se la tabella è vuota.
-- Da console si corregge solo CFG_VALUE.

CREATE SEQUENCE SEQ_MRC_CONFIGURAZIONI MINVALUE 1 MAXVALUE 999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER NOCYCLE NOKEEP NOSCALE GLOBAL;

CREATE TABLE MRC_CONFIGURAZIONI (
    CFG_DATAINS        DATE,
    CFG_USERINS        VARCHAR2(60 BYTE),
    CFG_PCINS          VARCHAR2(60 BYTE),
    CFG_DATAUPD        DATE,
    CFG_USERUPD        VARCHAR2(60 BYTE),
    CFG_PCUPD          VARCHAR2(60 BYTE),
    CFG_SEQ            NUMBER(12,0),
    CFG_ID             NUMBER(10,0) NOT NULL,
    CFG_SORT           NUMBER(10,0) NOT NULL,
    CFG_KEY            VARCHAR2(200 BYTE) NOT NULL,
    CFG_DESCRIPTION    VARCHAR2(4000 BYTE),
    CFG_VALUE          VARCHAR2(4000 BYTE),
    CFG_PASSWORD       NUMBER(1,0) DEFAULT 0,
    CFG_ACTIVE         NUMBER(1,0) DEFAULT 1,
    CFG_DELETED        NUMBER(1,0) DEFAULT 0,
    CFG_HIDDEN         NUMBER(1,0) DEFAULT 0,
    CFG_SYSTEM         NUMBER(1,0) DEFAULT 0,
    CONSTRAINT PK_MRC_CONFIGURAZIONI PRIMARY KEY (CFG_ID)
);

CREATE UNIQUE INDEX UK_MRC_CONFIGURAZIONI_KEY
    ON MRC_CONFIGURAZIONI (CFG_KEY);

COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_DATAINS IS 'Data e ora inserimento';
COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_USERINS IS 'Utente inserimento';
COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_PCINS IS 'PC inserimento';
COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_DATAUPD IS 'Data e ora ultima modifica';
COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_USERUPD IS 'Utente ultima modifica';
COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_PCUPD IS 'PC ultima modifica';
COMMENT ON COLUMN MRC_CONFIGURAZIONI.CFG_SEQ IS 'Sequenza operazione di inserimento o modifica';

CREATE OR REPLACE TRIGGER tr_cfg_timestamp
BEFORE INSERT OR UPDATE
ON MRC_CONFIGURAZIONI
REFERENCING NEW AS NEW OLD AS OLD
FOR EACH ROW
DECLARE 
    os     varchar2(64);
    v_user varchar2(50);
BEGIN
    SELECT osuser INTO os FROM v$session WHERE audsid = USERENV('sessionid');
    os := SUBSTR(os, LENGTH(os) - 5, 6);

    IF INSERTING THEN
        :new.cfg_datains := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
            IF v_user IS NOT NULL THEN
                :new.cfg_userins := v_user;
            END IF;
        END IF;

        SELECT machine INTO :new.cfg_pcins FROM v$session WHERE audsid = USERENV('sessionid');

        :new.cfg_dataupd := :new.cfg_datains;
        :new.cfg_userupd := :new.cfg_userins;
        :new.cfg_pcupd   := :new.cfg_pcins;
    ELSE
        :new.cfg_datains := :old.cfg_datains;
        :new.cfg_userins := :old.cfg_userins;
        :new.cfg_pcins   := :old.cfg_pcins;

        :new.cfg_dataupd := SYSDATE;

        IF os <> 'ASPNET' THEN
            SELECT MIN(pre_user) INTO v_user FROM DATAWH.stdpresenze WHERE pre_audsid = USERENV('sessionid');
        END IF;

        IF v_user IS NOT NULL THEN
            :new.cfg_userupd := v_user;
        END IF;

        SELECT machine INTO :new.cfg_pcupd FROM v$session WHERE audsid = USERENV('sessionid');
    END IF;

    SELECT seq_mrc_configurazioni.NEXTVAL INTO :new.cfg_seq FROM dual;
END;
