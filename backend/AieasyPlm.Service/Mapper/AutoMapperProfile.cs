using AieasyPlm.Domain.Entities;
using AieasyPlm.Service.Dtos;
using AutoMapper;

namespace AieasyPlm.Service.Mapper;

public class AutoMapperProfile : Profile
{
    public AutoMapperProfile()
    {
        CreateMap<AUSR, AusrDto>()
            .ForMember(d => d.SignPicBase64, o => o.MapFrom(s => s.SignPic != null ? Convert.ToBase64String(s.SignPic) : null));
        CreateMap<CreateUpdateAusrDto, AUSR>();
        CreateMap<ADIC, AdicDto>().ReverseMap();
        CreateMap<ADICS, AdicsDto>().ReverseMap();
    }
}
