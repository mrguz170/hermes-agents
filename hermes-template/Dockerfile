FROM nousresearch/hermes-agent:v0.23.4@sha256:ef0650d523ee1b5ab32c779acabc446d9936869a9932591553688a62bcf0c42f

USER root
COPY --chmod=0755 hermes-template/bootstrap.sh /opt/owner-bootstrap/bootstrap.sh
COPY hermes-template/config.yaml.template /opt/owner-bootstrap/config.yaml
COPY hermes-template/SOUL.md.template /opt/owner-bootstrap/SOUL.md
ENTRYPOINT ["/opt/owner-bootstrap/bootstrap.sh"]
